using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Payments;
using WorkerMarketplace.Core.Trust;
using WorkerMarketplace.Tests.Bookings;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;
using static WorkerMarketplace.Tests.Bookings.BookingApi;

namespace WorkerMarketplace.Tests.Trust;

/// <summary>
/// Admin booking pages (§8, step 10.2): list filters, search, detail (address and payments only when allowed),
/// cancel with the customer-caused flag, and manual completion after the follow-up wait. Real SQL Server, rolled back.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class AdminBookingTests : IDisposable
{
    private const string Admin = "/api/v1/admin/bookings";
    private static readonly object NotReachable = new { code = "customer-not-reachable", text = "Customer unreachable for 2 hours after the worker arrived." };
    private static readonly object ManualReason = new { text = "Customer confirmed by phone to support that the work is done." };

    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;
    private BookingTestWorld? _world;

    public AdminBookingTests()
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
    public async Task The_list_finds_work_waiting_48_hours_and_rejects_unknown_values()
    {
        var (customer, _, waiting) = await SubmittedAsync();
        var (_, _, fresh) = await SubmittedAsync("13:00");
        await SetSubmittedAgoAsync(waiting, TimeSpan.FromHours(49));
        var admin = await TestAccounts.StaffAsync(_factory, "bookings.view");

        var list = await Json(await _client.Get(admin, $"{Admin}?awaitingConfirmationHours=48&pageSize=100"));
        var all = await Json(await _client.Get(admin, $"{Admin}?status=WorkSubmitted&pageSize=100"));
        var badStatus = await _client.Get(admin, $"{Admin}?status=Sleeping");
        var badRange = await _client.Get(admin, $"{Admin}?createdFrom=2026-12-10&createdTo=2026-12-01");

        var numbers = list.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("bookingPublicId").GetGuid()).ToList();
        Assert.Contains(Guid.Parse(waiting), numbers);
        Assert.DoesNotContain(Guid.Parse(fresh), numbers);
        Assert.True(all.GetProperty("totalCount").GetInt32() >= 2);
        var item = all.GetProperty("items").EnumerateArray().First(i => i.GetProperty("bookingPublicId").GetGuid() == Guid.Parse(waiting));
        Assert.Equal("Sita S.", item.GetProperty("customerName").GetString());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badStatus.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badRange.StatusCode);
        _ = customer;
    }

    [DatabaseFact]
    public async Task Search_finds_a_booking_by_the_customers_phone_and_needs_two_characters()
    {
        var world = await WorldAsync();
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync()));
        var phone = await _factory.WithDbValueAsync(db => db.Set<Core.Identity.User>().AsNoTracking()
            .Where(u => u.Id == customer.Account.UserId).Select(u => u.PhoneNumber!).SingleAsync());
        var admin = await TestAccounts.StaffAsync(_factory, "bookings.view");

        var found = await Json(await _client.SendAsync(admin, HttpMethod.Post, $"{Admin}/search", new { q = phone[4..9] + " " + phone[9..] }));
        var byNumber = await Json(await _client.SendAsync(admin, HttpMethod.Post, $"{Admin}/search",
            new { q = await NumberOfAsync(bookingId) }));
        var tooShort = await _client.SendAsync(admin, HttpMethod.Post, $"{Admin}/search", new { q = "W" });

        Assert.Contains(Guid.Parse(bookingId), found.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("bookingPublicId").GetGuid()));
        Assert.Equal(Guid.Parse(bookingId), Assert.Single(byNumber.GetProperty("items").EnumerateArray()).GetProperty("bookingPublicId").GetGuid());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, tooShort.StatusCode);
    }

    [DatabaseFact]
    public async Task Detail_hides_the_address_before_acceptance_and_payments_without_payments_view()
    {
        var world = await WorldAsync();
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync()));
        var viewer = await TestAccounts.StaffAsync(_factory, "bookings.view");
        var full = await TestAccounts.StaffAsync(_factory, "bookings.view", "payments.view", "bookings.cancel");

        var requested = await Json(await _client.Get(viewer, $"{Admin}/{bookingId}"));
        await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { });
        var accepted = await Json(await _client.Get(full, $"{Admin}/{bookingId}"));
        var unknown = await _client.Get(viewer, $"{Admin}/{Guid.NewGuid()}");

        var requestedCustomer = requested.GetProperty("parties").GetProperty("customer");
        Assert.Equal(JsonValueKind.Null, requestedCustomer.GetProperty("addressText").ValueKind);
        Assert.Equal(JsonValueKind.Null, requested.GetProperty("payments").ValueKind);
        Assert.Empty(Strings(requested.GetProperty("allowedActions")));
        Assert.Equal(JsonValueKind.String, accepted.GetProperty("parties").GetProperty("customer").GetProperty("addressText").ValueKind);
        Assert.Equal(JsonValueKind.Array, accepted.GetProperty("payments").ValueKind);
        Assert.Equal(["cancel"], Strings(accepted.GetProperty("allowedActions")));
        Assert.Contains(accepted.GetProperty("timeline").EnumerateArray(), t => t.GetProperty("action").GetString() == "accept");
        Assert.Equal("Chat is available inside a dispute or complaint case.", accepted.GetProperty("chatNote").GetString());
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(2, await _factory.WithDbValueAsync(db => db.Set<AuditLog>().AsNoTracking()
            .CountAsync(a => a.Action == "booking.view" && a.EntityId == bookingId)));
    }

    [DatabaseFact]
    public async Task After_travel_a_customer_caused_cancel_charges_the_visit_fee_and_otherwise_nothing()
    {
        var world = await WorldAsync();
        await SetVisitFeeAsync(world, 300);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var caused = await TravellingAsync(world, customer, worker, "10:00");
        var notCaused = await TravellingAsync(world, customer, worker, "13:00");
        var admin = await TestAccounts.StaffAsync(_factory, "bookings.view", "bookings.cancel");

        var missingFlag = await Cancel(admin, caused, new { reason = NotReachable });
        var withFee = await Cancel(admin, caused, new { reason = NotReachable, customerCaused = true });
        var withoutFee = await Cancel(admin, notCaused, new { reason = NotReachable, customerCaused = false });
        var feeBody = await Json(withFee);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, missingFlag.StatusCode);
        Assert.Equal("REQUIRED", await FieldCode(missingFlag, "customerCaused"));
        Assert.Equal(HttpStatusCode.OK, withFee.StatusCode);
        Assert.Equal(300m, feeBody.GetProperty("cancellationFee").GetDecimal());
        Assert.True(feeBody.GetProperty("feePayable").GetBoolean());
        Assert.False((await Json(withoutFee)).GetProperty("feePayable").GetBoolean());
        var feeBooking = await StoredAsync(caused);
        Assert.Equal("Admin", feeBooking.CancelledByRole);
        Assert.Equal(300m, feeBooking.CancellationFee);
        var item = await _factory.WithDbValueAsync(db => db.Set<Payment>().AsNoTracking()
            .SingleAsync(p => p.BookingId == feeBooking.Id && p.Purpose == PaymentPurpose.CancellationFee));
        Assert.Equal(PaymentStatus.Pending, item.Status);
        Assert.Equal(2, await LedgerLinesAsync(feeBooking.Id)); // L-1v: customer owes, provider is owed
        var freeBooking = await StoredAsync(notCaused);
        Assert.Null(freeBooking.CancellationFee);
        Assert.Equal(0, await LedgerLinesAsync(freeBooking.Id));
    }

    [DatabaseFact]
    public async Task Work_in_progress_cannot_be_cancelled_by_an_admin()
    {
        var (_, _, bookingId) = await SubmittedAsync();
        var admin = await TestAccounts.StaffAsync(_factory, "bookings.view", "bookings.cancel");

        var response = await Cancel(admin, bookingId, new { reason = NotReachable, customerCaused = false });
        var noReason = await Cancel(admin, bookingId, new { customerCaused = false });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("INVALID_STATE_TRANSITION", await Code(response));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, noReason.StatusCode);
    }

    [DatabaseFact]
    public async Task Manual_completion_needs_48_hours_and_the_follow_up_case_and_posts_one_balanced_journal()
    {
        var (_, _, bookingId) = await SubmittedAsync();
        var stored = await StoredAsync(bookingId);
        var followUp = await FollowUpCaseAsync(stored.Id);
        var admin = await TestAccounts.StaffAsync(_factory, "bookings.view", "bookings.complete-manual");

        await SetSubmittedAgoAsync(bookingId, TimeSpan.FromHours(47));
        var tooEarly = await Complete(admin, bookingId, new { followUpCaseId = followUp, reason = ManualReason });
        await SetSubmittedAgoAsync(bookingId, TimeSpan.FromHours(49));
        var detail = await Json(await _client.Get(admin, $"{Admin}/{bookingId}"));
        var noCase = await Complete(admin, bookingId, new { followUpCaseId = Guid.NewGuid(), reason = ManualReason });
        var completed = await Complete(admin, bookingId, new { followUpCaseId = followUp, reason = ManualReason });
        var body = await Json(completed);

        Assert.Equal(HttpStatusCode.Conflict, tooEarly.StatusCode);
        Assert.Equal("MANUAL_COMPLETE_NOT_ALLOWED", await Code(tooEarly));
        Assert.Equal(["completeManual"], Strings(detail.GetProperty("allowedActions")));
        Assert.Equal("FOLLOW_UP_CASE_REQUIRED", await Code(noCase));
        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
        Assert.Equal("Completed", body.GetProperty("status").GetString());
        Assert.Equal("AdminManual", body.GetProperty("completionMethod").GetString());
        var after = await StoredAsync(bookingId);
        Assert.Equal(CompletionMethod.AdminManual, after.CompletionMethod);
        var lines = await _factory.WithDbValueAsync(db => db.Set<LedgerEntry>().AsNoTracking()
            .Where(e => e.BookingId == after.Id).ToListAsync());
        Assert.NotEmpty(lines);
        Assert.Single(lines.Select(l => l.JournalId).Distinct());
        Assert.Equal(lines.Sum(l => l.Debit), lines.Sum(l => l.Credit));
        Assert.Equal(1, await _factory.WithDbValueAsync(db => db.Set<Commission>().AsNoTracking()
            .CountAsync(c => c.BookingId == after.Id)));
        var history = await _factory.WithDbValueAsync(db => db.Set<BookingStatusChange>().AsNoTracking()
            .Where(c => c.BookingId == after.Id).OrderByDescending(c => c.Id).FirstAsync());
        Assert.Equal("complete-manual", history.Action);
        Assert.Equal("Admin", history.ActorRole);
    }

    [DatabaseFact]
    public async Task A_disputed_booking_cannot_be_completed_manually()
    {
        var (_, _, bookingId) = await SubmittedAsync();
        var stored = await StoredAsync(bookingId);
        var followUp = await FollowUpCaseAsync(stored.Id);
        await SetSubmittedAgoAsync(bookingId, TimeSpan.FromHours(49));
        await _factory.WithDbAsync(async db =>
        {
            var booking = await db.Set<Booking>().SingleAsync(b => b.Id == stored.Id);
            booking.HasOpenDispute = true;
            await db.SaveChangesAsync();
        });
        var admin = await TestAccounts.StaffAsync(_factory, "bookings.view", "bookings.complete-manual");

        var response = await Complete(admin, bookingId, new { followUpCaseId = followUp, reason = ManualReason });

        Assert.Equal("MANUAL_COMPLETE_NOT_ALLOWED", await Code(response));
    }

    // ---------- helpers ----------

    private async Task<BookingTestWorld> WorldAsync()
    {
        if (_world is null)
        {
            _world = await BookingTestWorld.CreateAsync(_factory);
            await _world.SetCommissionAsync(10);
        }

        return _world;
    }

    private async Task<(TestCustomer Customer, TestProvider Worker, string BookingId)> SubmittedAsync(string localTime = "10:00")
    {
        var world = await WorldAsync();
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync(localTime)));
        Assert.Equal(HttpStatusCode.OK, (await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { })).StatusCode);
        await _client.Post(worker.Account, Booking(bookingId) + "/start-travel", new { });
        var code = (await Json(await _client.Get(customer.Account, Booking(bookingId) + "/otp/arrival"))).GetProperty("code").GetString();
        await _client.Post(worker.Account, Booking(bookingId) + "/verify-arrival", new { code });
        await _client.Post(worker.Account, Booking(bookingId) + "/start-work", new { });
        var submitted = await _client.Post(worker.Account, Booking(bookingId) + "/submit-work", new { notes = "Fixed the tap." });
        Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        return (customer, worker, bookingId);
    }

    private async Task<string> TravellingAsync(BookingTestWorld world, TestCustomer customer, TestProvider worker, string localTime)
    {
        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync(localTime)));
        Assert.Equal(HttpStatusCode.OK, (await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.Post(worker.Account, Booking(bookingId) + "/start-travel", new { })).StatusCode);
        return bookingId;
    }

    private Task<HttpResponseMessage> Cancel(TestAccount admin, string bookingId, object body) =>
        _client.SendAsync(admin, HttpMethod.Post, $"{Admin}/{bookingId}/cancel", body, idempotencyKey: true);

    private Task<HttpResponseMessage> Complete(TestAccount admin, string bookingId, object body) =>
        _client.SendAsync(admin, HttpMethod.Post, $"{Admin}/{bookingId}/complete-manual", body, idempotencyKey: true);

    private Task SetSubmittedAgoAsync(string bookingId, TimeSpan ago) =>
        _factory.WithDbAsync(async db =>
        {
            var booking = await db.Set<Booking>().SingleAsync(b => b.PublicId == Guid.Parse(bookingId));
            booking.WorkSubmittedAt = _factory.Clock.UtcNow.UtcDateTime - ago;
            await db.SaveChangesAsync();
        });

    private async Task<Guid> FollowUpCaseAsync(long bookingId)
    {
        var id = Guid.CreateVersion7();
        await _factory.WithDbAsync(async db =>
        {
            var now = _factory.Clock.UtcNow.UtcDateTime;
            db.Set<SupportCase>().Add(new SupportCase
            {
                PublicId = id,
                CaseNumber = "CS-T" + Random.Shared.Next(100000, 999999),
                Type = CaseType.CompletionFollowUp,
                BookingId = bookingId,
                RaisedByRole = ActorRoles.System,
                Status = CaseStatus.Open,
                FirstResponseDueAt = now.AddHours(4),
                ResolutionDueAt = now.AddDays(2),
            });
            await db.SaveChangesAsync();
        });
        return id;
    }

    private Task SetVisitFeeAsync(BookingTestWorld world, decimal fee) =>
        _factory.WithDbAsync(async db =>
        {
            var service = await db.Set<Service>().SingleAsync(s => s.PublicId == world.Data.FixedService);
            service.VisitFee = fee;
            await db.SaveChangesAsync();
        });

    private Task<Booking> StoredAsync(string bookingId) =>
        _factory.WithDbValueAsync(db => db.Set<Booking>().AsNoTracking().SingleAsync(b => b.PublicId == Guid.Parse(bookingId)));

    private Task<string> NumberOfAsync(string bookingId) =>
        _factory.WithDbValueAsync(db => db.Set<Booking>().AsNoTracking()
            .Where(b => b.PublicId == Guid.Parse(bookingId)).Select(b => b.BookingNumber).SingleAsync());

    private Task<int> LedgerLinesAsync(long bookingId) =>
        _factory.WithDbValueAsync(db => db.Set<LedgerEntry>().AsNoTracking().CountAsync(e => e.BookingId == bookingId));
}
