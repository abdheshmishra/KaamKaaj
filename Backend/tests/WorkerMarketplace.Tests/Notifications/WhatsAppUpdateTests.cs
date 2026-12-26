using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Notifications;
using WorkerMarketplace.Core.Communication;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Tests.Bookings;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;
using static WorkerMarketplace.Tests.Bookings.BookingApi;

namespace WorkerMarketplace.Tests.Notifications;

/// <summary>
/// WhatsApp (D-131): sign-in codes, and a message to customer, worker and admin when a booking is made, accepted and
/// finished. Real SQL Server, rolled back; WhatsApp is the capturing fake.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class WhatsAppUpdateTests : IDisposable
{
    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public WhatsAppUpdateTests()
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
    public async Task Booked_accepted_and_finished_tell_the_customer_the_worker_and_the_admin_once_each()
    {
        var (customer, worker, bookingId) = await BookAsync();
        var people = new[] { await PhoneAsync(customer.Account.UserId), await PhoneAsync(worker.Account.UserId), await AddAdminAsync() };
        await AddAdminAsync(UserStatus.Deactivated); // someone who left hears nothing; checked by the count below

        await ProcessAsync();
        AssertOneEach(people, "requested");

        await OkAsync(_client.Post(worker.Account, Booking(bookingId) + "/accept", new { }));
        await ProcessAsync();
        await ProcessAsync(); // nothing is sent twice
        AssertOneEach(people, "accepted");
        Assert.DoesNotContain(_factory.Sms.All, m => m.Message.Contains("accepted")); // not by SMS as well

        await HandInAsync(customer, worker, bookingId);
        await ProcessAsync();
        AssertOneEach(people, "finished");

        var toCustomer = _factory.WhatsApp.Updates.Where(u => u.Phone == people[0]).ToList();
        Assert.Equal(3, toCustomer.Count); // travel, arrival and start are not on WhatsApp
        Assert.All(toCustomer, u => Assert.Contains("Hari", u.Message.Text));
        Assert.All(_factory.WhatsApp.Updates, u => Assert.DoesNotContain("+977", u.Message.Text));
    }

    [DatabaseFact]
    public async Task A_refused_number_is_not_tried_again_and_a_failure_is_and_neither_stops_the_others()
    {
        var (customer, worker, _) = await BookAsync();
        await AddAdminAsync();
        _factory.WhatsApp.Failures.Enqueue(new WhatsAppUndeliverableException("no WhatsApp"));
        _factory.WhatsApp.Failures.Enqueue(new HttpRequestException("Meta is down"));
        var before = await _factory.WithDbValueAsync(db => db.Set<OutboxMessage>().MaxAsync(m => m.Id));

        await ProcessAsync();

        var rows = await RowsAfterAsync(before);
        Assert.Equal(OutboxStatus.Dead, rows[0].Status);
        Assert.Equal(OutboxStatus.Failed, rows[1].Status);
        Assert.All(rows.Skip(2), r => Assert.Equal(OutboxStatus.Sent, r.Status));
        Assert.All(rows, r => Assert.DoesNotContain("+977", r.PayloadJson));

        _factory.Clock.Advance(TimeSpan.FromSeconds(31));
        await ProcessAsync();
        Assert.Equal(OutboxStatus.Sent, (await RowsAfterAsync(before))[1].Status);
        Assert.DoesNotContain(await PhoneAsync(customer.Account.UserId), _factory.WhatsApp.Updates.Select(u => u.Phone));
        Assert.Contains(await PhoneAsync(worker.Account.UserId), _factory.WhatsApp.Updates.Select(u => u.Phone));
    }

    [DatabaseFact]
    public async Task Without_WhatsApp_nothing_is_queued_and_the_app_notification_still_goes_out()
    {
        _factory.WhatsApp.IsConfigured = false;
        var before = await _factory.WithDbValueAsync(db => db.Set<OutboxMessage>().MaxAsync(m => (long?)m.Id)) ?? 0;
        var (_, worker, _) = await BookAsync();

        await ProcessAsync();

        Assert.Empty(await RowsAfterAsync(before));
        Assert.True(await _factory.WithDbValueAsync(db => db.Set<Notification>()
            .AnyAsync(n => n.UserId == worker.Account.UserId && n.Type == "booking.requested")));
    }

    [DatabaseFact]
    public async Task A_sign_in_code_goes_by_WhatsApp_and_a_failure_says_so()
    {
        var phone = AuthApiFactory.RandomPhone();
        var sent = await _client.PostAsJsonAsync("/api/v1/auth/send-otp", new { phone, purpose = "Login", deviceId = "wa-1" });
        Assert.Equal(HttpStatusCode.Accepted, sent.StatusCode);
        Assert.Matches("^[0-9]{6}$", _factory.WhatsApp.LastCodeFor(phone));
        Assert.Empty(_factory.Sms.All);

        _factory.WhatsApp.Failures.Enqueue(new HttpRequestException("Meta is down"));
        var failed = await _client.PostAsJsonAsync("/api/v1/auth/send-otp",
            new { phone = AuthApiFactory.RandomPhone(), purpose = "Login", deviceId = "wa-2" });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
    }

    [DatabaseFact]
    public async Task Codes_can_still_go_by_SMS_when_set_so()
    {
        using var factory = new AuthApiFactory(DatabaseFactAttribute.ConnectionString!);
        factory.Settings["Otp:Channel"] = "Sms";
        using var client = factory.CreateHttpsClient();
        var phone = AuthApiFactory.RandomPhone();

        var sent = await client.PostAsJsonAsync("/api/v1/auth/send-otp", new { phone, purpose = "Login", deviceId = "wa-3" });

        Assert.Equal(HttpStatusCode.Accepted, sent.StatusCode);
        Assert.Contains("code is ", Assert.Single(factory.Sms.All).Message);
        Assert.Empty(factory.WhatsApp.Codes);
    }

    // ---------- helpers ----------

    private async Task<(TestCustomer Customer, TestProvider Worker, string BookingId)> BookAsync()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync()));
        return (customer, worker, bookingId);
    }

    private void AssertOneEach(string[] phones, string what)
    {
        foreach (var phone in phones)
        {
            Assert.Single(_factory.WhatsApp.Updates, u => u.Phone == phone && u.Message.Template.Contains(what));
        }

        // Exactly the customer, the worker and every active admin: nobody else.
        var admins = _factory.WhatsApp.Updates.Count(u => u.Message.Template.Contains(what) && u.Message.Template.EndsWith("_admin", StringComparison.Ordinal));
        Assert.Equal(_activeAdmins, admins);
    }

    private int _activeAdmins;

    private async Task<string> AddAdminAsync(UserStatus status = UserStatus.Active)
    {
        var phone = "+977" + AuthApiFactory.RandomPhone();
        await _factory.WithDbAsync(async db =>
        {
            var admin = new User
            {
                FullName = "Test Admin", Email = $"{Guid.NewGuid():N}@example.org", PhoneNumber = phone, IsStaff = true, Status = status,
            };
            db.Set<User>().Add(admin);
            await db.SaveChangesAsync();
            db.Set<UserRole>().Add(new UserRole { UserId = admin.Id, RoleId = RoleId.Admin, GrantedAt = DateTime.UtcNow });
            await db.SaveChangesAsync();
            // The development database has admins of its own.
            _activeAdmins = await db.Set<User>().CountAsync(u => u.IsStaff && u.Status == UserStatus.Active && u.PhoneNumber != null
                && db.Set<UserRole>().Any(r => r.UserId == u.Id && r.RoleId == RoleId.Admin && r.RevokedAt == null));
        });
        return phone;
    }

    private async Task HandInAsync(TestCustomer customer, TestProvider worker, string bookingId)
    {
        await OkAsync(_client.Post(worker.Account, Booking(bookingId) + "/start-travel", new { }));
        var code = await Json(await _client.Get(customer.Account, $"{Booking(bookingId)}/otp/arrival"));
        await OkAsync(_client.Post(worker.Account, Booking(bookingId) + "/verify-arrival", new { code = code.GetProperty("code").GetString() }));
        await OkAsync(_client.Post(worker.Account, Booking(bookingId) + "/start-work", new { }));
        await OkAsync(_client.Post(worker.Account, Booking(bookingId) + "/submit-work", new { notes = "Fixed the leaking tap." }));
    }

    private static async Task OkAsync(Task<HttpResponseMessage> call) => Assert.Equal(HttpStatusCode.OK, (await call).StatusCode);

    private Task<string> PhoneAsync(long userId) =>
        _factory.WithDbValueAsync(db => db.Set<User>().AsNoTracking().Where(u => u.Id == userId).Select(u => u.PhoneNumber!).SingleAsync());

    private Task<List<OutboxMessage>> RowsAfterAsync(long id) =>
        _factory.WithDbValueAsync(db => db.Set<OutboxMessage>().AsNoTracking()
            .Where(m => m.Id > id && m.Channel == OutboxChannel.WhatsApp).OrderBy(m => m.Id).ToListAsync());

    private async Task ProcessAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<OutboxProcessor>().ProcessDueAsync(default);
    }
}
