using System.Net;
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
/// Critical notifications also go by SMS (step 8.6, D-101, FR-NOT-002): booking accepted, cancelled, worker on the way,
/// problem reported. Real SQL Server, rolled back; the SMS sender is the capturing fake.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class SmsAlertTests : IDisposable
{
    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;
    private long _firstId = -1;
    private long _firstUserId = -1;

    public SmsAlertTests()
    {
        _factory = new AuthApiFactory(DatabaseFactAttribute.ConnectionString ?? "Data Source=(none)");
        _factory.WhatsApp.IsConfigured = false; // with WhatsApp set up, "accepted" goes there instead (D-131)
        _client = _factory.CreateHttpsClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [DatabaseFact]
    public async Task Accepting_and_starting_travel_text_the_customer_once_each_and_a_request_texts_nobody()
    {
        await StartAsync();
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var customerPhone = await PhoneAsync(customer.Account.UserId);
        var workerPhone = await PhoneAsync(worker.Account.UserId);
        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync()));
        await ProcessAsync(); // booking.requested: not critical
        Assert.Empty(AlertsTo(workerPhone));

        Assert.Equal(HttpStatusCode.OK, (await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { })).StatusCode);
        await ProcessAsync(); // one round: the notification, its push, and the SMS it queued
        var accepted = Assert.Single(AlertsTo(customerPhone));
        await ProcessAsync(); // nothing left: no second SMS
        Assert.Single(AlertsTo(customerPhone));
        Assert.StartsWith("Worker Marketplace: Hari accepted your ", accepted);
        Assert.EndsWith(" booking.", accepted);
        Assert.Empty(AlertsTo(workerPhone)); // never told about their own action

        Assert.Equal(HttpStatusCode.OK, (await _client.Post(worker.Account, Booking(bookingId) + "/start-travel", new { })).StatusCode);
        await ProcessAsync();
        await ProcessAsync();
        Assert.Equal(2, AlertsTo(customerPhone).Count);
        Assert.StartsWith("Worker Marketplace: Hari is on the way for your ", AlertsTo(customerPhone)[1]);

        var rows = await SmsRowsAsync();
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.Equal(OutboxStatus.Sent, r.Status));
        Assert.All(rows, r => Assert.DoesNotContain("+977", r.PayloadJson)); // ids only, never the phone number
    }

    [DatabaseFact]
    public async Task A_cancellation_texts_only_the_other_side_in_their_language()
    {
        await StartAsync();
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        await _factory.WithDbAsync(db => db.Set<User>().Where(u => u.Id == worker.Account.UserId)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.PreferredLanguage, "ne")));
        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync()));
        await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { });
        await ProcessAsync();
        await ProcessAsync();

        var cancelled = await _client.Post(customer.Account, Booking(bookingId) + "/cancel",
            new { reasonCode = "changed-my-mind", expectedFee = 0 });
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        await ProcessAsync();
        await ProcessAsync();

        var toWorker = Assert.Single(AlertsTo(await PhoneAsync(worker.Account.UserId)));
        Assert.StartsWith("Worker Marketplace: ", toWorker);
        Assert.EndsWith("काम रद्द भयो।", toWorker);
        Assert.DoesNotContain(AlertsTo(await PhoneAsync(customer.Account.UserId)), m => m.Contains("cancelled"));
    }

    [DatabaseFact]
    public async Task A_gateway_that_is_down_holds_up_neither_the_push_nor_the_list_and_the_SMS_is_tried_again()
    {
        await StartAsync();
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var customerPhone = await PhoneAsync(customer.Account.UserId);
        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync()));
        await ProcessAsync();
        _factory.Sms.FailNext = 1;

        await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { });
        await ProcessAsync();
        await ProcessAsync(); // the SMS fails

        var acceptEvent = await _factory.WithDbValueAsync(db => db.Set<OutboxMessage>().AsNoTracking()
            .SingleAsync(m => m.IdempotencyKey == $"booking.accepted:{bookingId}"));
        Assert.Equal(OutboxStatus.Sent, acceptEvent.Status); // the notification and push went out
        var failed = Assert.Single(await SmsRowsAsync());
        Assert.Equal(OutboxStatus.Failed, failed.Status);
        Assert.Equal(1, failed.Attempts);
        Assert.Contains("gateway down", failed.LastError);
        Assert.Empty(AlertsTo(customerPhone));

        await ProcessAsync(); // not due yet
        Assert.Empty(AlertsTo(customerPhone));
        _factory.Clock.Advance(TimeSpan.FromSeconds(31));
        await ProcessAsync();
        Assert.Single(AlertsTo(customerPhone));
        Assert.Equal(OutboxStatus.Sent, Assert.Single(await SmsRowsAsync()).Status);
    }

    [DatabaseFact]
    public async Task A_reported_problem_texts_the_provider_and_nobody_gets_an_SMS_without_a_phone_number()
    {
        await StartAsync();
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var workerPhone = await PhoneAsync(worker.Account.UserId);
        var customerPhone = await PhoneAsync(customer.Account.UserId);
        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync()));
        await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { });

        // The customer's phone number is gone (e.g. account removal in progress): their SMS is skipped, not retried.
        await _factory.WithDbAsync(db => db.Set<User>().Where(u => u.Id == customer.Account.UserId)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.PhoneNumber, (string?)null)));
        await ProcessAsync();
        var skipped = Assert.Single(await SmsRowsAsync());
        Assert.Equal(OutboxStatus.Sent, skipped.Status);
        Assert.Empty(AlertsTo(customerPhone));

        await HandInAsync(customer, worker, bookingId);
        var report = await _client.Post(customer.Account, Booking(bookingId) + "/report-problem",
            new { categoryCode = "poor-quality", description = "The tap still drips after the visit, please check again." });
        Assert.Equal(HttpStatusCode.OK, report.StatusCode);
        await ProcessAsync();
        await ProcessAsync();
        await ProcessAsync();

        var toWorker = Assert.Single(AlertsTo(workerPhone));
        Assert.StartsWith("Worker Marketplace: ", toWorker);
        Assert.Contains("reported a problem with the ", toWorker);
    }

    [DatabaseFact]
    public async Task Without_an_SMS_gateway_no_SMS_is_queued_and_the_notification_still_goes_out()
    {
        await StartAsync();
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync()));
        await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { });

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var processor = ActivatorUtilities.CreateInstance<OutboxProcessor>(scope.ServiceProvider, new NoGateway());
            await processor.ProcessDueAsync(default);
        }

        Assert.Empty(await SmsRowsAsync());
        var types = await _factory.WithDbValueAsync(db => db.Set<Notification>().AsNoTracking()
            .Where(n => n.UserId == customer.Account.UserId).Select(n => n.Type).ToListAsync());
        Assert.Contains("booking.accepted", types);
    }

    /// <summary>A server with no gateway set up (every environment but Development, until OD-15).</summary>
    private sealed class NoGateway : Application.Abstractions.ISmsSender
    {
        public Task SendAsync(string phoneNumberE164, string message, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("No SMS gateway is configured.");

        public bool IsConfigured => false;
    }

    // ---------- helpers ----------

    /// <summary>Travel, arrival code, work and hand-in, as the worker would.</summary>
    private async Task HandInAsync(TestCustomer customer, TestProvider worker, string bookingId)
    {
        await _client.Post(worker.Account, Booking(bookingId) + "/start-travel", new { });
        var code = await Json(await _client.Get(customer.Account, $"{Booking(bookingId)}/otp/arrival"));
        await _client.Post(worker.Account, Booking(bookingId) + "/verify-arrival", new { code = code.GetProperty("code").GetString() });
        await _client.Post(worker.Account, Booking(bookingId) + "/start-work", new { });
        var submitted = await _client.Post(worker.Account, Booking(bookingId) + "/submit-work", new { notes = "Fixed the leaking tap." });
        Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
    }

    private List<string> AlertsTo(string phone) =>
        [.. _factory.Sms.All.Where(m => m.Phone == phone && m.Message.StartsWith("Worker Marketplace:", StringComparison.Ordinal))
            .Select(m => m.Message)];

    private Task<string> PhoneAsync(long userId) =>
        _factory.WithDbValueAsync(db => db.Set<User>().AsNoTracking().Where(u => u.Id == userId)
            .Select(u => u.PhoneNumber!).SingleAsync());

    /// <summary>
    /// SMS rows made during this test for the people this test made. The dev database may hold older rows, and an
    /// event the real server has not sent yet is handled by the test's worker round too, so both are left out.
    /// </summary>
    private async Task<List<OutboxMessage>> SmsRowsAsync()
    {
        var (after, newUsers) = (_firstId, _firstUserId);
        var rows = await _factory.WithDbValueAsync(db => db.Set<OutboxMessage>().AsNoTracking()
            .Where(m => m.Channel == OutboxChannel.Sms && m.Id > after).OrderBy(m => m.Id).ToListAsync());
        var ours = await _factory.WithDbValueAsync(db => db.Set<Notification>().AsNoTracking()
            .Where(n => n.UserId > newUsers).Select(n => n.PublicId).ToListAsync());
        return [.. rows.Where(r => ours.Any(id => r.PayloadJson.Contains(id.ToString(), StringComparison.OrdinalIgnoreCase)))];
    }

    private async Task StartAsync()
    {
        _firstId = await _factory.WithDbValueAsync(db => db.Set<OutboxMessage>().MaxAsync(m => (long?)m.Id)) ?? 0;
        _firstUserId = await _factory.WithDbValueAsync(db => db.Set<User>().MaxAsync(u => (long?)u.Id)) ?? 0;
    }

    private async Task<int> ProcessAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<OutboxProcessor>().ProcessDueAsync(default);
    }
}
