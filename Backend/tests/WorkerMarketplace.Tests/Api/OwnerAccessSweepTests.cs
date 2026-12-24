using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Application.Notifications;
using WorkerMarketplace.Tests.Bookings;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Files;
using WorkerMarketplace.Tests.Identity;
using WorkerMarketplace.Tests.Quotes;
using static WorkerMarketplace.Tests.Bookings.BookingApi;

namespace WorkerMarketplace.Tests.Api;

/// <summary>
/// The object-level sweep of step 11.2 (D-124, NFR-SEC-003) over every customer, provider and company endpoint that
/// takes a record id: another customer and another worker try each one on the first customer's real records (booking,
/// address, case, request for quotes, quote, payment, photo, chat message, notification, session). Reads must answer
/// 403 or 404; changes must be refused without a server error, and the records must be unchanged afterwards. A new
/// endpoint with an id fails the sweep until it is listed here. Real SQL Server, rolled back.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed partial class OwnerAccessSweepTests : IDisposable
{
    /// <summary>
    /// Open to everyone by design (catalog, public profiles, slots, payment pages, links by token, reason lists).
    /// </summary>
    private static readonly HashSet<string> PublicParameters = new(StringComparer.Ordinal)
    {
        "categoryId", "serviceId", "providerId", "checkoutId", "outcome", "provider", "token", "listCode",
    };

    /// <summary>
    /// Ids of records this sweep does not build (company members and invitations, applications, payouts, reviews,
    /// inspection offers, days off). They get an unknown id: the answer must still be a refusal, never a server error.
    /// Their owner rules are covered by the tests of their own steps.
    /// </summary>
    private static readonly HashSet<string> UnbuiltParameters = new(StringComparer.Ordinal)
    {
        "applicationId", "invitationId", "memberId", "payoutId", "reviewId", "offerId", "id",
    };

    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public OwnerAccessSweepTests()
    {
        _factory = new AuthApiFactory(DatabaseFactAttribute.ConnectionString ?? "Data Source=(none)");
        _client = _factory.CreateHttpsClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [GeneratedRegex(@"\{(\w+)(:[^}]*)?\}")]
    private static partial Regex RouteParameter();

    private sealed record OwnedEndpoint(string Method, string Route, List<string> Parameters);

    private List<OwnedEndpoint> Endpoints()
    {
        var found = new List<OwnedEndpoint>();
        foreach (var endpoint in _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>())
        {
            var route = (endpoint.RoutePattern.RawText ?? "").Replace("api/v{version:apiVersion}/", "", StringComparison.Ordinal);
            if (route.StartsWith("admin/", StringComparison.Ordinal) || route.StartsWith("support/", StringComparison.Ordinal)
                || route.StartsWith("test-only", StringComparison.Ordinal) || endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            {
                continue;
            }

            var parameters = RouteParameter().Matches(route).Select(m => m.Groups[1].Value).ToList();
            if (parameters.Count == 0 || parameters.All(PublicParameters.Contains))
            {
                continue;
            }

            foreach (var method in endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["GET"])
            {
                found.Add(new OwnedEndpoint(method, route, parameters));
            }
        }

        return found;
    }

    [DatabaseFact]
    public async Task Nobody_else_can_read_or_change_a_customers_records()
    {
        var owner = await OwnerWorldAsync();
        var world = owner.World;
        var otherCustomer = await world.CustomerAsync("Gita Gurung");
        var otherWorker = await world.WorkerAsync();
        var before = await SnapshotAsync(owner);

        var endpoints = Endpoints();
        var unknown = endpoints.SelectMany(e => e.Parameters)
            .Where(p => !owner.Ids.ContainsKey(p) && !UnbuiltParameters.Contains(p) && !PublicParameters.Contains(p))
            .Distinct().ToList();
        Assert.True(unknown.Count == 0, "Add these route ids to the sweep: " + string.Join(", ", unknown));

        var problems = new List<string>();
        foreach (var endpoint in endpoints)
        {
            var url = "/api/v1/" + RouteParameter().Replace(endpoint.Route, m =>
                owner.Ids.TryGetValue(m.Groups[1].Value, out var id) ? id
                : UnbuiltParameters.Contains(m.Groups[1].Value) ? Guid.NewGuid().ToString()
                : "x");
            foreach (var outsider in new[] { (Account: otherCustomer.Account, Who: "another customer"), (Account: otherWorker.Account, Who: "another worker") })
            {
                var method = new HttpMethod(endpoint.Method);
                var answer = await _client.SendAsync(outsider.Account, method, url, method == HttpMethod.Get ? null : new { },
                    idempotencyKey: method != HttpMethod.Get, ifMatch: method == HttpMethod.Get ? null : "\"x\"");
                var status = (int)answer.StatusCode;
                var refused = method == HttpMethod.Get
                    ? status is 403 or 404
                    : status is 400 or 403 or 404 or 412 or 422 or 428;
                if (!refused)
                {
                    problems.Add($"{endpoint.Method} {url} as {outsider.Who}: {status} "
                        + await answer.Content.ReadAsStringAsync());
                }
            }
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
        Assert.Equal(before, await SnapshotAsync(owner));
        Assert.True(endpoints.Count > 60, $"Only {endpoints.Count} endpoints found");
    }

    private sealed record OwnerWorld(BookingTestWorld World, TestCustomer Customer, TestProvider Worker,
        Dictionary<string, string> Ids, string DisputedBooking, string JobRequest);

    /// <summary>
    /// A customer with a disputed job (chat message, photo, case), a paid-for job waiting for payment, a request for
    /// quotes with the worker's quote, a saved address, notifications and a session.
    /// </summary>
    private async Task<OwnerWorld> OwnerWorldAsync()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();

        var disputed = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync("10:00")));
        await Step(worker.Account, disputed, "accept", new { });
        var message = await Json(await _client.Post(customer.Account, $"/api/v1/bookings/{disputed}/messages",
            new { clientMessageId = Guid.NewGuid(), body = "Please bring a spare washer." }));
        await WorkUntilSubmittedAsync(customer, worker, disputed);
        var photo = await UploadPhotoAsync(customer.Account);
        var problem = await Json(await _client.Post(customer.Account, Booking(disputed) + "/report-problem",
            new { categoryCode = "work-not-completed", description = "The tap still leaks after the repair, water on the floor.", uploadIds = new[] { photo } }));

        var paidJob = await _client.BookAsync(customer, OnlineRequest(world.Request(customer, worker, await world.TomorrowAsync("14:00"))));
        await Step(worker.Account, paidJob, "accept", new { });
        await WorkUntilSubmittedAsync(customer, worker, paidJob);
        var completion = (await Json(await _client.Get(customer.Account, Booking(paidJob) + "/otp/completion"))).GetProperty("code").GetString();
        await Step(worker.Account, paidJob, "verify-completion", new { code = completion });
        var payment = await Json(await _client.Post(customer.Account, "/api/v1/payments/initiate",
            new { bookingId = paidJob, purpose = "BookingPayment", returnUrl = "http://localhost:5173/bookings/pay-return" }));

        var jobRequest = await _client.AskForQuotesAsync(world, customer);
        var quote = await Json(await _client.Post(worker.Account, QuoteApi.JobRequest(jobRequest) + "/quotes",
            QuoteApi.Quote(QuoteApi.SlotOn(world, 1, "10:00"))));

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<OutboxProcessor>().ProcessDueAsync(default);
        }

        var notification = (await Json(await _client.Get(customer.Account, "/api/v1/notifications")))
            .GetProperty("items")[0].GetProperty("notificationId").GetString()!;
        var session = (await Json(await _client.Get(customer.Account, "/api/v1/auth/sessions")))
            .GetProperty("items")[0].GetProperty("sessionId").GetString()!;

        var ids = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["bookingId"] = disputed,
            ["addressId"] = customer.AddressId.ToString(),
            ["caseId"] = Prop(problem, "case", "publicId"),
            ["jobRequestId"] = jobRequest,
            ["quoteId"] = Prop(quote, "quoteId"),
            ["paymentId"] = Prop(payment, "paymentPublicId"),
            ["fileId"] = photo.ToString(),
            ["messageId"] = Prop(message, "messageId"),
            ["notificationId"] = notification,
            ["sessionId"] = session,
            ["purpose"] = "completion",
            ["versionNo"] = "1",
        };
        return new OwnerWorld(world, customer, worker, ids, disputed, jobRequest);
    }

    private static string Prop(JsonElement body, params string[] path)
    {
        var value = body;
        foreach (var name in path)
        {
            if (value.ValueKind != JsonValueKind.Object || !value.TryGetProperty(name, out value))
            {
                throw new InvalidOperationException($"No {string.Join('.', path)} in: {body}");
            }
        }

        return value.GetString()!;
    }

    /// <summary>What an outsider's attempts must not change.</summary>
    private Task<string> SnapshotAsync(OwnerWorld owner) =>
        _factory.WithDbValueAsync(async db =>
        {
            var bookings = await db.Set<Booking>().AsNoTracking().Where(b => b.CustomerUserId == owner.Customer.Account.UserId)
                .OrderBy(b => b.Id).Select(b => new { b.Status, b.ProviderId, b.PaymentMethod, b.HasOpenDispute }).ToListAsync();
            var changes = await db.Set<BookingStatusChange>().CountAsync(c => db.Set<Booking>()
                .Any(b => b.Id == c.BookingId && b.CustomerUserId == owner.Customer.Account.UserId));
            var addresses = await db.Set<WorkerMarketplace.Core.Customers.Address>()
                .CountAsync(a => a.UserId == owner.Customer.Account.UserId);
            return JsonSerializer.Serialize(new { bookings, changes, addresses });
        });

    private static Dictionary<string, object?> OnlineRequest(object request)
    {
        var body = JsonSerializer.Deserialize<Dictionary<string, object?>>(JsonSerializer.Serialize(request))!;
        body["paymentMethod"] = "Online";
        return body;
    }

    private async Task WorkUntilSubmittedAsync(TestCustomer customer, TestProvider worker, string bookingId)
    {
        await Step(worker.Account, bookingId, "start-travel", new { });
        var arrival = (await Json(await _client.Get(customer.Account, Booking(bookingId) + "/otp/arrival"))).GetProperty("code").GetString();
        await Step(worker.Account, bookingId, "verify-arrival", new { code = arrival });
        await Step(worker.Account, bookingId, "start-work", new { });
        await Step(worker.Account, bookingId, "submit-work", new { notes = "Fixed the tap." });
    }

    private async Task Step(TestAccount account, string bookingId, string action, object body)
    {
        var answer = await _client.Post(account, Booking(bookingId) + "/" + action, body);
        Assert.True(answer.IsSuccessStatusCode, $"{action}: {(int)answer.StatusCode} {await answer.Content.ReadAsStringAsync()}");
    }

    private async Task<Guid> UploadPhotoAsync(TestAccount account)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/uploads");
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", account.AccessToken);
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(TestImages.JpegWithGps());
        file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");
        form.Add(file, "file", "IMG_0001.jpg");
        form.Add(new StringContent("CaseEvidence"), "purpose");
        request.Content = form;
        var answer = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Created, answer.StatusCode);
        return (await Json(answer)).GetProperty("uploadId").GetGuid();
    }
}
