using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using WorkerMarketplace.Application.Notifications;
using WorkerMarketplace.Tests.Bookings;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;
using static WorkerMarketplace.Tests.Bookings.BookingApi;

namespace WorkerMarketplace.Tests.Realtime;

/// <summary>
/// The live-update hub (step 8.2, D-097, API §13): who may connect and follow a booking, what each side receives, and
/// that payloads carry ids and status only. Real SQL Server, rolled back; SignalR over long polling in memory.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class RealtimeHubTests : IDisposable
{
    private static readonly string[] EventNames =
    [
        "BookingStatusChanged", "BookingAssignmentChanged", "InboxItemAdded", "InboxItemRemoved", "JobRequestUpdated",
        "QuoteVersionSubmitted", "QuoteVersionStatusChanged", "InspectionOfferSubmitted", "ExtraWorkFlagged",
        "ReviewReceived", "CaseUpdated", "CaseMessageCreated", "NotificationCreated", "OtpIssued",
    ];

    // Every field a live event may carry: ids, status words and times — nothing personal (API §13).
    private static readonly HashSet<string> AllowedFields =
    [
        "bookingId", "status", "previousStatus", "action", "occurredAtUtc", "memberUserId", "change", "kind", "id",
        "reason", "jobRequestId", "quoteId", "versionNo", "offerId", "flagId", "reviewId", "caseId", "messageId",
        "notificationId", "type", "purpose", "expiresAtUtc",
    ];

    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;
    private readonly List<HubConnection> _connections = [];

    public RealtimeHubTests()
    {
        _factory = new AuthApiFactory(DatabaseFactAttribute.ConnectionString ?? "Data Source=(none)");
        _client = _factory.CreateHttpsClient();
    }

    // Synchronous on purpose: xunit 2 here calls Dispose, not DisposeAsync, and only Dispose rolls the test back.
    public void Dispose()
    {
        foreach (var connection in _connections)
        {
            connection.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }

        _client.Dispose();
        _factory.Dispose();
    }

    [DatabaseFact]
    public async Task Both_sides_see_an_accept_live_with_ids_and_status_only()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var workerScreen = await ConnectAsync(worker.Account);
        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync()));
        await ProcessAsync();
        var customerScreen = await ConnectAsync(customer.Account);
        await customerScreen.Connection.InvokeAsync("JoinBooking", Guid.Parse(bookingId));

        await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { });
        await ProcessAsync();

        var changed = await customerScreen.WaitForAsync("BookingStatusChanged",
            e => e.GetProperty("status").GetString() == "Accepted");
        Assert.Equal(bookingId, changed.GetProperty("bookingId").GetString());
        Assert.Equal("Requested", changed.GetProperty("previousStatus").GetString());
        Assert.Equal("accept", changed.GetProperty("action").GetString());
        var notice = await customerScreen.WaitForAsync("NotificationCreated");
        Assert.Equal("booking.accepted", notice.GetProperty("type").GetString());

        // The worker's own screen updates too: the request arrived, then left the inbox when taken.
        var added = await workerScreen.WaitForAsync("InboxItemAdded");
        Assert.Equal("booking", added.GetProperty("kind").GetString());
        var removed = await workerScreen.WaitForAsync("InboxItemRemoved");
        Assert.Equal("Taken", removed.GetProperty("reason").GetString());
        await workerScreen.WaitForAsync("BookingStatusChanged", e => e.GetProperty("status").GetString() == "Accepted");

        Assert.All(customerScreen.Received.Concat(workerScreen.Received),
            e => Assert.All(e.Payload.EnumerateObject(), field => Assert.Contains(field.Name, AllowedFields)));
    }

    [DatabaseFact]
    public async Task Only_the_customer_hears_that_a_code_is_ready_and_never_the_code_itself()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync()));
        await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { });
        await ProcessAsync();
        var customerScreen = await ConnectAsync(customer.Account);
        var workerScreen = await ConnectAsync(worker.Account);
        await customerScreen.Connection.InvokeAsync("JoinBooking", Guid.Parse(bookingId));
        await workerScreen.Connection.InvokeAsync("JoinBooking", Guid.Parse(bookingId));

        var travel = await _client.Post(worker.Account, Booking(bookingId) + "/start-travel", new { });
        await ProcessAsync();

        Assert.Equal(HttpStatusCode.OK, travel.StatusCode);
        var issued = await customerScreen.WaitForAsync("OtpIssued");
        Assert.Equal(bookingId, issued.GetProperty("bookingId").GetString());
        Assert.Equal("arrival", issued.GetProperty("purpose").GetString());
        Assert.True(issued.GetProperty("expiresAtUtc").GetDateTime() > DateTime.UtcNow.AddMinutes(-60));
        await workerScreen.WaitForAsync("BookingStatusChanged", e => e.GetProperty("status").GetString() == "WorkerEnRoute");
        await customerScreen.WaitForAsync("BookingStatusChanged", e => e.GetProperty("status").GetString() == "WorkerEnRoute");
        Assert.DoesNotContain(workerScreen.Received, e => e.Name == "OtpIssued");

        // Watching the booking and being on it: the change still arrives once per screen.
        Assert.Single(customerScreen.Received, e => e.Name == "BookingStatusChanged"
            && e.Payload.GetProperty("status").GetString() == "WorkerEnRoute");
        Assert.Single(workerScreen.Received, e => e.Name == "BookingStatusChanged"
            && e.Payload.GetProperty("status").GetString() == "WorkerEnRoute");
        Assert.All(customerScreen.Received.Concat(workerScreen.Received),
            e => Assert.All(e.Payload.EnumerateObject(), field => Assert.Contains(field.Name, AllowedFields)));
    }

    [DatabaseFact]
    public async Task Someone_not_on_the_booking_cant_follow_it_and_it_looks_like_it_doesnt_exist()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var otherCustomer = await world.CustomerAsync("Gita Rai");
        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync()));
        var stranger = await ConnectAsync(otherCustomer.Account);
        var party = await ConnectAsync(worker.Account);

        var notTheirs = await Assert.ThrowsAsync<HubException>(() =>
            stranger.Connection.InvokeAsync("JoinBooking", Guid.Parse(bookingId)));
        var noSuchBooking = await Assert.ThrowsAsync<HubException>(() =>
            stranger.Connection.InvokeAsync("JoinBooking", Guid.NewGuid()));
        await party.Connection.InvokeAsync("JoinBooking", Guid.Parse(bookingId));
        await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { });
        await ProcessAsync();
        await party.WaitForAsync("BookingStatusChanged", e => e.GetProperty("status").GetString() == "Accepted");

        Assert.Contains("NOT_FOUND", notTheirs.Message, StringComparison.Ordinal);
        Assert.Equal(notTheirs.Message, noSuchBooking.Message);
        Assert.Empty(stranger.Received);
    }

    [DatabaseFact]
    public async Task Without_a_valid_sign_in_the_hub_refuses_to_connect()
    {
        var anonymous = await _client.PostAsync(new Uri("/hubs/realtime/negotiate?negotiateVersion=1", UriKind.Relative),
            null);
        var badToken = await _client.PostAsync(
            new Uri("/hubs/realtime/negotiate?negotiateVersion=1&access_token=not-a-token", UriKind.Relative), null);

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, badToken.StatusCode);
    }

    [DatabaseFact]
    public async Task A_member_the_job_is_moved_away_from_stops_receiving_its_updates()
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
        await ProcessAsync();
        var bikashScreen = await ConnectAsync(bikash);
        await bikashScreen.Connection.InvokeAsync("JoinBooking", Guid.Parse(bookingId));
        var sunilScreen = await ConnectAsync(sunil);

        await _client.Post(company.Account, Booking(bookingId) + "/reassign", new { memberUserId = sunil.PublicId });
        await ProcessAsync();
        var moved = await bikashScreen.WaitForAsync("BookingAssignmentChanged");
        await sunilScreen.WaitForAsync("BookingAssignmentChanged");
        var joinAfterMove = await Assert.ThrowsAsync<HubException>(() =>
            bikashScreen.Connection.InvokeAsync("JoinBooking", Guid.Parse(bookingId)));

        // Later changes reach Sunil but not Bikash any more.
        var cancelled = await _client.Post(customer.Account, Booking(bookingId) + "/cancel",
            new { reasonCode = "changed-my-mind", expectedFee = 0 });
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        await ProcessAsync();
        await sunilScreen.WaitForAsync("BookingStatusChanged", e => e.GetProperty("status").GetString() == "Cancelled");
        await Task.Delay(500);

        Assert.Equal("Reassigned", moved.GetProperty("change").GetString());
        Assert.Equal(sunil.PublicId.ToString(), moved.GetProperty("memberUserId").GetString());
        Assert.Contains("NOT_FOUND", joinAfterMove.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(bikashScreen.Received, e => e.Name == "BookingStatusChanged"
            && e.Payload.GetProperty("status").GetString() == "Cancelled");
    }

    private async Task<Screen> ConnectAsync(TestAccount account)
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(_factory.Server.BaseAddress, "hubs/realtime"), options =>
            {
                options.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
                options.AccessTokenProvider = () => Task.FromResult<string?>(account.AccessToken);
                options.Transports = HttpTransportType.LongPolling;
            })
            .Build();
        var screen = new Screen(connection);
        foreach (var name in EventNames)
        {
            connection.On<JsonElement>(name, payload => screen.Received.Enqueue((name, payload)));
        }

        await connection.StartAsync();
        _connections.Add(connection);
        return screen;
    }

    private async Task ProcessAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<OutboxProcessor>().ProcessDueAsync(default);
    }

    private sealed record Screen(HubConnection Connection)
    {
        public ConcurrentQueue<(string Name, JsonElement Payload)> Received { get; } = new();

        public async Task<JsonElement> WaitForAsync(string name, Func<JsonElement, bool>? match = null)
        {
            var until = DateTime.UtcNow.AddSeconds(10);
            while (DateTime.UtcNow < until)
            {
                foreach (var (eventName, payload) in Received)
                {
                    if (eventName == name && (match is null || match(payload)))
                    {
                        return payload;
                    }
                }

                await Task.Delay(50);
            }

            throw new TimeoutException($"No {name} event arrived. Received: {string.Join(", ", Received.Select(e => e.Name))}");
        }
    }
}
