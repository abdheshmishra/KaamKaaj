using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkerMarketplace.Application.Notifications;
using WorkerMarketplace.Core.Communication;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Tests.Bookings;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;
using static WorkerMarketplace.Tests.Bookings.BookingApi;

namespace WorkerMarketplace.Tests.Notifications;

/// <summary>
/// The outbox worker turning saved events into notifications and pushes, and the notification list (step 8.1,
/// D-096, FR-NOT-001…004). Real SQL Server, rolled back.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class NotificationTests : IDisposable
{
    private const string Url = "/api/v1/notifications";
    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public NotificationTests()
    {
        _factory = new AuthApiFactory(DatabaseFactAttribute.ConnectionString ?? "Data Source=(none)");
        _client = _factory.CreateHttpsClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [DatabaseFact]
    public async Task Accepting_tells_the_customer_in_the_customer_app_and_not_the_worker_who_did_it()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var customerAppToken = await AddTokenAsync(customer.Account, ClientApp.CustomerApp);
        var providerAppToken = await AddTokenAsync(customer.Account, ClientApp.ProviderApp);
        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync()));
        await ProcessAsync(); // booking.requested → the worker
        _factory.Push.Sent.Clear();

        await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { });
        await ProcessAsync();

        var customerList = await Json(await _client.Get(customer.Account, Url));
        var item = Assert.Single(customerList.GetProperty("items").EnumerateArray(),
            i => i.GetProperty("type").GetString() == "booking.accepted");
        Assert.Equal("Booking accepted", item.GetProperty("title").GetString());
        Assert.StartsWith("Hari accepted your ", item.GetProperty("body").GetString());
        Assert.Equal($"/bookings/{bookingId}", item.GetProperty("deepLink").GetString());
        Assert.Equal(bookingId, item.GetProperty("bookingId").GetString());
        Assert.Equal("Customer", item.GetProperty("side").GetString());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("readAtUtc").ValueKind);
        Assert.Equal(1, customerList.GetProperty("unreadCount").GetInt32());

        // The worker got the request, but not their own accept.
        var workerTypes = await TypesForAsync(worker.Account.UserId);
        Assert.Equal(["booking.requested"], workerTypes);

        // Push only to the customer app, with the app's link; nothing personal in the title.
        var push = Assert.Single(_factory.Push.Sent);
        Assert.Equal(customerAppToken, push.Token);
        Assert.NotEqual(providerAppToken, push.Token);
        Assert.Equal($"workermarketplace://booking/{bookingId}", push.Data["url"]);
        Assert.Equal("booking.accepted", push.Data["type"]);
        Assert.Equal(item.GetProperty("notificationId").GetString(), push.Data["notificationId"]);
        Assert.Equal("Booking accepted", push.Title);
    }

    [DatabaseFact]
    public async Task Texts_are_in_the_persons_language_at_the_time_and_carry_no_phone_or_address()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        await SetLanguageAsync(worker.Account.UserId, "ne");

        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync()));
        await ProcessAsync();
        await SetLanguageAsync(worker.Account.UserId, "en"); // later changes don't rewrite old entries

        var row = await _factory.WithDbValueAsync(db => db.Set<Notification>().AsNoTracking()
            .SingleAsync(n => n.UserId == worker.Account.UserId));
        Assert.Equal("नयाँ बुकिङ अनुरोध", row.Title);
        Assert.StartsWith("Sita ले ", row.Body);
        Assert.Equal($"/work/jobs/{bookingId}", row.DeepLink);
        Assert.Equal(NotificationSide.Provider, row.Side);
        Assert.DoesNotContain("Sharma", row.Body);
        Assert.DoesNotContain("+977", row.Body);
        Assert.DoesNotContain("Jhamsikhel", row.Body);
        Assert.NotNull(row.DeliveredAt);
    }

    [DatabaseFact]
    public async Task A_failed_push_is_tried_again_later_without_a_second_notification()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        await AddTokenAsync(worker.Account, ClientApp.ProviderApp);
        _factory.Push.FailNext = 1;

        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync()));
        await ProcessAsync();
        var afterFailure = await EventAsync($"booking.requested:{bookingId}");
        var soonAgain = await ProcessAsync(); // not due yet
        _factory.Clock.Advance(TimeSpan.FromSeconds(31));
        await ProcessAsync();
        var afterRetry = await EventAsync($"booking.requested:{bookingId}");

        Assert.Equal(OutboxStatus.Failed, afterFailure.Status);
        Assert.Equal(1, afterFailure.Attempts);
        Assert.Contains("could not be reached", afterFailure.LastError);
        Assert.Equal(0, soonAgain);
        Assert.Equal(OutboxStatus.Sent, afterRetry.Status);
        Assert.Null(afterRetry.LastError);
        Assert.Single(_factory.Push.Sent);
        var rows = await _factory.WithDbValueAsync(db => db.Set<Notification>()
            .CountAsync(n => n.OutboxMessageId == afterRetry.Id));
        Assert.Equal(1, rows);

        // The booking itself was made once.
        var bookings = await Json(await _client.Get(worker.Account, ProviderJobs + "?view=inbox"));
        Assert.Single(bookings.GetProperty("items").EnumerateArray());
    }

    [DatabaseFact]
    public async Task Someone_offline_finds_the_notifications_when_they_sign_in_later()
    {
        // Phase 8 exit check (D-095): the worker has no phone registered for push and no screen open, so nothing
        // reaches them when it happens; later they sign in on a new phone and everything is waiting.
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync()));
        var cancelled = await _client.Post(customer.Account, Booking(bookingId) + "/cancel",
            new { reasonCode = "changed-my-mind", expectedFee = 0 });
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        await ProcessAsync();
        Assert.Empty(_factory.Push.Sent); // nobody to push to

        await ProcessAsync(); // later rounds add nothing
        var phone = await _factory.WithDbValueAsync(db => db.Set<User>().AsNoTracking()
            .Where(u => u.Id == worker.Account.UserId).Select(u => u.PhoneNumber!).SingleAsync());
        var sent = await _client.PostAsJsonAsync("/api/v1/auth/send-otp", new { purpose = "Login", phone = phone[4..] });
        Assert.Equal(HttpStatusCode.Accepted, sent.StatusCode);
        var signedIn = await _client.PostAsJsonAsync("/api/v1/auth/verify-otp", new
        {
            purpose = "Login", phone = phone[4..], code = _factory.WhatsApp.LastCodeFor(phone[4..]), app = "ProviderApp",
            deviceName = "New phone", platform = "android",
        });
        Assert.Equal(HttpStatusCode.OK, signedIn.StatusCode);
        var token = (await Json(signedIn)).GetProperty("accessToken").GetString();

        using var list = new HttpRequestMessage(HttpMethod.Get, Url);
        list.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        var listed = await _client.SendAsync(list);
        Assert.True(listed.IsSuccessStatusCode, await listed.Content.ReadAsStringAsync());
        var page = await Json(listed);
        var types = page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("type").GetString()).ToList();
        Assert.Equal(["booking.cancelled", "booking.requested"], types); // newest first, each once
        Assert.Equal(2, page.GetProperty("unreadCount").GetInt32());
        Assert.All(page.GetProperty("items").EnumerateArray(),
            i => Assert.Equal(bookingId, i.GetProperty("bookingId").GetString()));
    }

    [DatabaseFact]
    public async Task An_event_that_keeps_failing_is_given_up_after_the_last_try()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        await AddTokenAsync(worker.Account, ClientApp.ProviderApp);
        _factory.Push.FailNext = 100;

        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync()));
        for (var i = 0; i < 8; i++)
        {
            await ProcessAsync();
            _factory.Clock.Advance(TimeSpan.FromHours(1.1));
        }

        var dead = await EventAsync($"booking.requested:{bookingId}");
        Assert.Equal(OutboxStatus.Dead, dead.Status);
        Assert.Equal(8, dead.Attempts);
        Assert.Equal(0, await ProcessAsync());
        Assert.Contains(_factory.Logs.Lines, line => line.Contains("given up", StringComparison.Ordinal));
    }

    [DatabaseFact]
    public async Task Assigning_and_moving_a_company_job_tells_the_customer_and_both_members()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var company = await world.CompanyAsync(freeMembers: 0);
        var bikash = await world.MemberAsync(company, "Bikash Rai");
        var sunil = await world.MemberAsync(company, "Sunil Gurung");
        var bookingId = await _client.BookAsync(customer,
            world.Request(customer, company, await world.TomorrowAsync(), expectedTotal: 700));
        await _client.Post(company.Account, Booking(bookingId) + "/accept", new { });
        await _client.Post(company.Account, Booking(bookingId) + "/assign", new { memberUserId = bikash.PublicId });

        // Moving twice used to fail: both moves had the same event key.
        var toSunil = await _client.Post(company.Account, Booking(bookingId) + "/reassign",
            new { memberUserId = sunil.PublicId });
        var backToBikash = await _client.Post(company.Account, Booking(bookingId) + "/reassign",
            new { memberUserId = bikash.PublicId });
        await ProcessAsync();

        Assert.Equal(HttpStatusCode.OK, toSunil.StatusCode);
        Assert.Equal(HttpStatusCode.OK, backToBikash.StatusCode);
        var customerBodies = await BodiesAsync(customer.Account.UserId, "booking.member-assigned");
        Assert.Equal(3, customerBodies.Count);
        Assert.Contains(customerBodies, b => b.StartsWith("Sunil will do your ", StringComparison.Ordinal));
        Assert.Equal(["booking.assigned-to-you", "booking.reassigned-away", "booking.assigned-to-you"],
            await TypesForAsync(bikash.UserId, "booking."));
        Assert.Equal(["booking.assigned-to-you", "booking.reassigned-away"], await TypesForAsync(sunil.UserId, "booking."));

        // The admin who made the changes is not told about them.
        Assert.DoesNotContain("booking.member-assigned", await TypesForAsync(company.Account.UserId));
    }

    [DatabaseFact]
    public async Task Marking_read_keeps_the_first_time_and_other_peoples_entries_are_not_found()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var first = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync()));
        var second = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync("14:00")));
        var third = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync("16:00")));
        await ProcessAsync();
        var list = await Json(await _client.Get(worker.Account, Url + "?limit=2"));
        var ids = list.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("notificationId").GetString()).ToList();
        var nextPage = await Json(await _client.Get(worker.Account,
            Url + "?limit=2&cursor=" + Uri.EscapeDataString(list.GetProperty("nextCursor").GetString()!)));

        var read = await _client.Post(worker.Account, $"{Url}/{ids[1]}/read", new { });
        var firstReadAt = await ReadAtAsync(ids[1]!);
        _factory.Clock.Advance(TimeSpan.FromMinutes(5));
        await _client.Post(worker.Account, $"{Url}/{ids[1]}/read", new { });
        var notMine = await _client.Post(customer.Account, $"{Url}/{ids[0]}/read", new { });
        var readAll = await Json(await _client.Post(worker.Account, Url + "/read-all", new { upToNotificationId = ids[1] }));
        var after = await Json(await _client.Get(worker.Account, Url + "?unreadOnly=true"));

        Assert.Equal(3, list.GetProperty("unreadCount").GetInt32());
        Assert.Equal(2, ids.Count);
        Assert.Single(nextPage.GetProperty("items").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, nextPage.GetProperty("nextCursor").ValueKind);
        Assert.Equal(HttpStatusCode.NoContent, read.StatusCode);
        Assert.Equal(firstReadAt, await ReadAtAsync(ids[1]!));
        Assert.Equal(HttpStatusCode.NotFound, notMine.StatusCode);
        Assert.Equal(1, readAll.GetProperty("markedCount").GetInt32()); // the oldest; the newest stays unread
        var stillUnread = Assert.Single(after.GetProperty("items").EnumerateArray());
        Assert.Equal(ids[0], stillUnread.GetProperty("notificationId").GetString());
        Assert.Equal(1, after.GetProperty("unreadCount").GetInt32());
        _ = (first, second, third);
    }

    [DatabaseFact]
    public async Task The_customer_app_shows_only_customer_entries_and_the_website_can_ask_for_one_side()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync()));
        await ProcessAsync();

        // The worker is signed in on the provider app: they see the provider entry.
        var providerApp = await Json(await _client.Get(worker.Account, Url));
        var asCustomer = await Json(await _client.Get(worker.Account, Url + "?side=customer"));
        var signedOut = await _client.GetAsync(new Uri(Url, UriKind.Relative));

        Assert.Single(providerApp.GetProperty("items").EnumerateArray());
        Assert.Empty(asCustomer.GetProperty("items").EnumerateArray());
        Assert.Equal(0, asCustomer.GetProperty("unreadCount").GetInt32());
        Assert.Equal(HttpStatusCode.Unauthorized, signedOut.StatusCode);
    }

    private async Task<int> ProcessAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<OutboxProcessor>().ProcessDueAsync(default);
    }

    private async Task<string> AddTokenAsync(TestAccount account, ClientApp app)
    {
        var token = $"ExponentPushToken[test-{Guid.NewGuid():N}]";
        await _factory.WithDbAsync(async db =>
        {
            db.Add(new DeviceToken
            {
                UserId = account.UserId, App = app, Platform = "android", Token = token, LastSeenAt = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
        });
        return token;
    }

    private Task SetLanguageAsync(long userId, string language) =>
        _factory.WithDbAsync(db => db.Set<User>().Where(u => u.Id == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.PreferredLanguage, language)));

    private Task<OutboxMessage> EventAsync(string key) =>
        _factory.WithDbValueAsync(db => db.Set<OutboxMessage>().AsNoTracking().SingleAsync(m => m.IdempotencyKey == key));

    private Task<List<string>> TypesForAsync(long userId, string prefix = "") =>
        _factory.WithDbValueAsync(db => db.Set<Notification>().AsNoTracking()
            .Where(n => n.UserId == userId && n.Type.StartsWith(prefix)).OrderBy(n => n.Id).Select(n => n.Type)
            .ToListAsync());

    private Task<List<string>> BodiesAsync(long userId, string type) =>
        _factory.WithDbValueAsync(db => db.Set<Notification>().AsNoTracking()
            .Where(n => n.UserId == userId && n.Type == type).OrderBy(n => n.Id).Select(n => n.Body).ToListAsync());

    private Task<DateTime?> ReadAtAsync(string id) =>
        _factory.WithDbValueAsync(db => db.Set<Notification>().AsNoTracking()
            .Where(n => n.PublicId == Guid.Parse(id)).Select(n => n.ReadAt).SingleAsync());
}
