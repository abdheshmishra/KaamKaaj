using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkerMarketplace.Application.Payments;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Payments;
using WorkerMarketplace.Infrastructure.Payments;
using WorkerMarketplace.Tests.Bookings;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;
using static WorkerMarketplace.Core.Payments.LedgerAccountType;
using static WorkerMarketplace.Tests.Bookings.BookingApi;

namespace WorkerMarketplace.Tests.Payments;

/// <summary>
/// Refunds and payment exceptions for staff (step 9.5, D-109): who bears a refund (provider L-6a / platform L-6c),
/// online refunds through the payment company (L-6b; a failure is reversed and can be retried without refunding
/// twice), manual transfers for cash (L-7), declines, accepting an agreed cash amount (L-11 + L-1 + L-3), and the
/// payment list / search / detail. Real SQL Server, rolled back.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class RefundTests : IDisposable
{
    private const string Refunds = "/api/v1/admin/refunds";
    private const string Payments = "/api/v1/admin/payments";
    private const string ReturnUrl = "http://localhost:5173/bookings/pay-return";
    private static readonly object Reason = new { text = "Refund agreed in the dispute resolution." };

    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;
    private BookingTestWorld? _world;

    public RefundTests()
    {
        _factory = new AuthApiFactory(DatabaseFactAttribute.ConnectionString ?? "Data Source=(none)");
        _client = _factory.CreateHttpsClient();
    }

    private TestPaymentGateway Gateway => _factory.Services.GetRequiredService<TestPaymentGateway>();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [DatabaseFact]
    public async Task A_provider_fault_online_refund_goes_back_through_the_company_and_is_taken_from_the_provider()
    {
        var (worker, bookingId, paymentId) = await PaidOnlineJobAsync();
        var admin = await TestAccounts.StaffAsync(_factory, "payments.view", "refunds.approve");
        var viewer = await TestAccounts.StaffAsync(_factory, "payments.view");
        var payableBefore = await BalanceAsync(ProviderPayable, worker.Provider.Id);
        var refund = await RequestAsync(paymentId, 200, FaultParty.Provider);
        var tooMuch = await Assert.ThrowsAsync<WorkerMarketplace.Core.Common.AppException>(
            () => RequestAsync(paymentId, 401, FaultParty.Provider));

        var detail = await _client.Get(admin, $"{Refunds}/{refund}");
        var etag = detail.Headers.ETag?.Tag;
        var byViewer = await Approve(viewer, refund, etag);
        var noEtag = await Approve(admin, refund, null);
        var approved = await Approve(admin, refund, etag);
        var approvedBody = await Json(approved);
        var again = await Approve(admin, refund, approved.Headers.ETag?.Tag);
        var after = await Json(await _client.Get(admin, $"{Refunds}/{refund}"));
        var list = await Json(await _client.Get(admin, $"{Refunds}?status=Processed&faultParty=Provider"));
        var earnings = await Json(await _client.Get(worker.Account, "/api/v1/provider/earnings"));

        Assert.Equal("REFUND_EXCEEDS_REFUNDABLE", tooMuch.Code);
        Assert.NotNull(etag);
        Assert.Equal(HttpStatusCode.Forbidden, byViewer.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionRequired, noEtag.StatusCode);
        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
        Assert.Equal("Processed", approvedBody.GetProperty("status").GetString());
        Assert.Equal("INVALID_STATE_TRANSITION", await Code(again));
        Assert.Equal(20m, after.GetProperty("refund").GetProperty("commissionReversed").GetDecimal());
        Assert.Equal(180m, after.GetProperty("remaining").GetDecimal());
        Assert.Equal("PartiallyRefunded", after.GetProperty("payment").GetProperty("status").GetString());
        Assert.Single(after.GetProperty("transactions").EnumerateArray());
        Assert.Contains(list.GetProperty("items").EnumerateArray(),
            i => i.GetProperty("refundPublicId").GetString() == refund.ToString());
        var deduction = Assert.Single(earnings.GetProperty("deductions").EnumerateArray());
        Assert.Equal(-180m, deduction.GetProperty("amount").GetDecimal());

        // Balances are debits minus credits: taking 180 back from the provider moves what it is owed up by 180.
        Assert.Equal(payableBefore + 180m, await BalanceAsync(ProviderPayable, worker.Provider.Id));
        await AssertJournalsBalanceAsync(bookingId);
        var lines = await RefundLinesAsync(refund);
        Assert.Equal(180m, lines.Where(l => l.Account == ProviderPayable).Sum(l => l.Debit));
        Assert.Equal(20m, lines.Where(l => l.Account == PlatformCommission).Sum(l => l.Debit));
        Assert.Equal(200m, lines.Where(l => l.Account == PaymentClearing).Sum(l => l.Credit)); // L-6b
    }

    [DatabaseFact]
    public async Task A_refused_online_refund_is_undone_and_a_retry_refunds_once_at_the_platforms_cost()
    {
        var (worker, bookingId, paymentId) = await PaidOnlineJobAsync();
        var admin = await TestAccounts.StaffAsync(_factory, "payments.view", "refunds.approve");
        var payableBefore = await BalanceAsync(ProviderPayable, worker.Provider.Id);
        var expenseBefore = await BalanceAsync(PlatformRefundExpense, null);
        var refund = await RequestAsync(paymentId, 600, FaultParty.Platform);

        Gateway.RefundsFail = true;
        var refused = await Json(await Approve(admin, refund, await EtagAsync(admin, refund)));
        Gateway.RefundsFail = false;
        Gateway.Down = true;
        var down = await Approve(admin, refund, await EtagAsync(admin, refund));
        Gateway.Down = false;
        var retried = await Json(await Approve(admin, refund, await EtagAsync(admin, refund)));
        var payment = await Json(await _client.Get(admin, $"{Payments}/{paymentId}"));

        Assert.Equal("Failed", refused.GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.ServiceUnavailable, down.StatusCode);
        Assert.Equal("Processed", retried.GetProperty("status").GetString());
        Assert.Equal("Refunded", payment.GetProperty("payment").GetProperty("status").GetString());
        var transactionId = payment.GetProperty("transactions").EnumerateArray()
            .First(t => t.GetProperty("kind").GetString() == "Verify").GetProperty("gatewayReference").GetString()!;
        Assert.Equal(1, Gateway.RefundCount(transactionId));
        Assert.Equal(payableBefore, await BalanceAsync(ProviderPayable, worker.Provider.Id)); // provider keeps its share
        Assert.Equal(expenseBefore + 540m, await BalanceAsync(PlatformRefundExpense, null));
        await AssertJournalsBalanceAsync(bookingId);
        var lines = await RefundLinesAsync(refund);
        Assert.Equal(2, lines.Where(l => l.IsReversal).Select(l => l.Journal).Distinct().Count()); // two undone tries
    }

    [DatabaseFact]
    public async Task Cash_refunds_are_recorded_as_manual_transfers_and_declines_post_nothing()
    {
        _world = await BookingTestWorld.CreateAsync(_factory);
        await _world.SetCommissionAsync(10);
        var customer = await _world.CustomerAsync();
        var worker = await _world.WorkerAsync();
        var bookingId = await SubmittedJobAsync(customer, worker, "Cash");
        await _client.Post(worker.Account, Booking(bookingId) + "/cash/record", new { purpose = "BookingPayment", amount = 600 });
        await _client.Post(customer.Account, Booking(bookingId) + "/confirm-completion", new { cashAmountConfirmed = 600 });
        var paymentId = await PaymentIdAsync(bookingId);
        var admin = await TestAccounts.StaffAsync(_factory, "payments.view", "refunds.approve");
        var refund = await RequestAsync(paymentId, 200, FaultParty.Provider);
        var other = await RequestAsync(paymentId, 100, FaultParty.Platform);
        var today = DateOnly.FromDateTime(_factory.Clock.UtcNow.UtcDateTime.AddHours(5).AddMinutes(45));
        object Transfer(decimal amount, DateOnly date) => new
        {
            transferType = "Bank", transferReference = "NIBL-TRF-55120", transferDate = date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            amount, reason = Reason,
        };

        var wrongWay = await Approve(admin, refund, await EtagAsync(admin, refund));
        var future = await Manual(admin, refund, Transfer(200, today.AddDays(2)));
        var wrongAmount = await Manual(admin, refund, Transfer(150, today));
        await SetDisputeAsync(bookingId, true);
        var disputed = await Manual(admin, refund, Transfer(200, today));
        await SetDisputeAsync(bookingId, false);
        var recorded = await Manual(admin, refund, Transfer(200, today));
        var recordedBody = await Json(recorded);
        var declined = await _client.SendAsync(admin, HttpMethod.Post, $"{Refunds}/{other}/decline", new { reason = Reason },
            idempotencyKey: true, ifMatch: await EtagAsync(admin, other));
        var declineProcessed = await _client.SendAsync(admin, HttpMethod.Post, $"{Refunds}/{refund}/decline",
            new { reason = Reason }, idempotencyKey: true, ifMatch: await EtagAsync(admin, refund));

        Assert.Equal("WRONG_REFUND_METHOD", await Code(wrongWay));
        Assert.Equal("IN_FUTURE", await FieldCode(future, "transferDate"));
        Assert.Equal("MUST_MATCH", await FieldCode(wrongAmount, "amount"));
        Assert.Equal("DISPUTE_OPEN", await Code(disputed));
        Assert.Equal(HttpStatusCode.OK, recorded.StatusCode);
        Assert.Equal("Processed", recordedBody.GetProperty("status").GetString());
        var recovery = recordedBody.GetProperty("recovery");
        Assert.Equal((180m, 20m), (recovery.GetProperty("amount").GetDecimal(), recovery.GetProperty("commissionReversed").GetDecimal()));
        Assert.Equal("Declined", (await Json(declined)).GetProperty("status").GetString());
        Assert.Equal("INVALID_STATE_TRANSITION", await Code(declineProcessed));
        Assert.Empty(await RefundLinesAsync(other));
        var lines = await RefundLinesAsync(refund);
        Assert.Equal(200m, lines.Where(l => l.Account == PlatformBank).Sum(l => l.Credit)); // L-7
        await AssertJournalsBalanceAsync(bookingId);
    }

    [DatabaseFact]
    public async Task An_agreed_cash_amount_is_accepted_with_commission_on_it_and_payment_pages_show_the_money()
    {
        _world = await BookingTestWorld.CreateAsync(_factory);
        await _world.SetCommissionAsync(10);
        var customer = await _world.CustomerAsync();
        var worker = await _world.WorkerAsync();
        var bookingId = await SubmittedJobAsync(customer, worker, "Cash");
        await _client.Post(worker.Account, Booking(bookingId) + "/cash/record", new { purpose = "BookingPayment", amount = 600 });
        await _client.Post(customer.Account, Booking(bookingId) + "/confirm-completion", new { cashAmountConfirmed = 500 });
        var paymentId = await PaymentIdAsync(bookingId);
        var exceptionId = await _factory.WithDbValueAsync(db => db.Set<ReconciliationException>()
            .Where(e => e.ExceptionType == ReconciliationExceptionType.CashMismatch
                        && db.Set<Payment>().Any(p => p.Id == e.PaymentId && p.PublicId == paymentId))
            .Select(e => e.PublicId).SingleAsync());
        var reconciler = await TestAccounts.StaffAsync(_factory, "payments.view", "payments.reconcile");
        var viewer = await TestAccounts.StaffAsync(_factory, "payments.view");
        var resolveUrl = $"{Payments}/reconciliation/{exceptionId}/resolve";
        var accept = new { resolution = "AcceptCashAmount", acceptedCashAmount = 500, reason = new { text = "Both agreed Rs 500 on the phone." } };

        var byViewer = await _client.Post(viewer, resolveUrl, accept);
        var reversal = await _client.Post(reconciler, resolveUrl, new
        {
            resolution = "CorrectWithReversal", reversal = new { journalId = Guid.NewGuid(), correctAmount = 500 },
            reason = new { text = "Trying the wrong option here." },
        });
        var noVersion = await _client.Post(reconciler, resolveUrl, accept);
        var queue = await Json(await _client.Get(viewer, $"{Payments}/reconciliation?status=Open&type=CashMismatch&pageSize=100"));
        var etag = queue.GetProperty("items").EnumerateArray()
            .Single(i => i.GetProperty("exceptionPublicId").GetString() == exceptionId.ToString()).GetProperty("etag").GetString();
        var resolved = await _client.SendAsync(reconciler, HttpMethod.Post, resolveUrl, accept, idempotencyKey: true, ifMatch: etag);
        var resolvedBody = await Json(resolved);
        var twice = await _client.SendAsync(reconciler, HttpMethod.Post, resolveUrl, accept, idempotencyKey: true, ifMatch: etag);
        var detail = await Json(await _client.Get(viewer, $"{Payments}/{paymentId}"));
        var list = await Json(await _client.Get(viewer, $"{Payments}?status=Paid&method=Cash"));
        var badStatus = await _client.Get(viewer, $"{Payments}?status=Lost");
        var search = await Json(await _client.Post(viewer, $"{Payments}/search",
            new { q = detail.GetProperty("payment").GetProperty("bookingNumber").GetString() }));
        var byCustomer = await _client.Get(customer.Account, $"{Payments}/{paymentId}");

        Assert.Equal(HttpStatusCode.Forbidden, byViewer.StatusCode);
        Assert.Equal("RESOLUTION_NOT_ALLOWED", await Code(reversal));
        Assert.Equal((HttpStatusCode)428, noVersion.StatusCode);
        Assert.Equal(HttpStatusCode.OK, resolved.StatusCode);
        Assert.Equal(500m, resolvedBody.GetProperty("commissionBase").GetDecimal());
        Assert.Equal(3, resolvedBody.GetProperty("journalsPosted").GetArrayLength()); // L-11, L-1, L-3
        Assert.Equal("ALREADY_IN_STATE", await Code(twice));
        Assert.Equal("Paid", detail.GetProperty("payment").GetProperty("status").GetString());
        Assert.Equal(500m, detail.GetProperty("payment").GetProperty("amount").GetDecimal());
        Assert.StartsWith("RC-", detail.GetProperty("payment").GetProperty("receiptNumber").GetString());
        Assert.Contains(list.GetProperty("items").EnumerateArray(),
            i => i.GetProperty("paymentPublicId").GetString() == paymentId.ToString());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badStatus.StatusCode);
        Assert.Contains(search.GetProperty("items").EnumerateArray(),
            i => i.GetProperty("paymentPublicId").GetString() == paymentId.ToString());
        Assert.Equal(HttpStatusCode.Forbidden, byCustomer.StatusCode);

        Assert.Equal(50m, await BalanceAsync(ProviderCashCommissionDue, worker.Provider.Id));
        var booking = await StoredAsync(bookingId);
        var commission = await _factory.WithDbValueAsync(db => db.Set<Commission>().AsNoTracking()
            .SingleAsync(c => c.BookingId == booking.Id));
        Assert.Equal((500m, 50m, 450m), (commission.GrossAmount, commission.CommissionAmount, commission.NetAmount));
        await AssertJournalsBalanceAsync(bookingId);
    }

    // ---------- helpers ----------

    private Task<HttpResponseMessage> Approve(TestAccount admin, Guid refund, string? etag) =>
        _client.SendAsync(admin, HttpMethod.Post, $"{Refunds}/{refund}/approve", new { reason = Reason },
            idempotencyKey: true, ifMatch: etag);

    private async Task<HttpResponseMessage> Manual(TestAccount admin, Guid refund, object body) =>
        await _client.SendAsync(admin, HttpMethod.Post, $"{Refunds}/{refund}/record-manual", body, idempotencyKey: true,
            ifMatch: await EtagAsync(admin, refund));

    private async Task<string?> EtagAsync(TestAccount admin, Guid refund) =>
        (await _client.Get(admin, $"{Refunds}/{refund}")).Headers.ETag?.Tag;

    /// <summary>What the dispute resolution (Phase 10) will call.</summary>
    private async Task<Guid> RequestAsync(Guid paymentId, decimal amount, FaultParty fault)
    {
        using var scope = _factory.Services.CreateScope();
        var refund = await scope.ServiceProvider.GetRequiredService<RefundService>()
            .RequestAsync(paymentId, amount, fault, null, "Test refund", default);
        return refund.PublicId;
    }

    private async Task<decimal> BalanceAsync(LedgerAccountType type, long? providerId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<Ledger>().BalanceAsync(type, providerId, default);
    }

    private async Task AssertJournalsBalanceAsync(string bookingId)
    {
        var booking = await StoredAsync(bookingId);
        var unbalanced = await _factory.WithDbValueAsync(db => db.Set<LedgerEntry>()
            .Where(e => e.BookingId == booking.Id).GroupBy(e => e.JournalId)
            .Where(g => g.Sum(e => e.Debit) != g.Sum(e => e.Credit)).CountAsync());
        Assert.Equal(0, unbalanced);
    }

    private sealed record Line(LedgerAccountType Account, Guid Journal, decimal Debit, decimal Credit, bool IsReversal);

    private Task<List<Line>> RefundLinesAsync(Guid refundId) =>
        _factory.WithDbValueAsync(db => (from e in db.Set<LedgerEntry>()
                                         join r in db.Set<Refund>() on e.RefundId equals r.Id
                                         join a in db.Set<LedgerAccount>() on e.AccountId equals a.Id
                                         where r.PublicId == refundId
                                         select new Line(a.AccountType, e.JournalId, e.Debit, e.Credit,
                                             e.ReversesEntryId != null)).ToListAsync());

    private Task SetDisputeAsync(string bookingId, bool open) =>
        _factory.WithDbAsync(async db =>
        {
            var booking = await db.Set<Booking>().SingleAsync(b => b.PublicId == Guid.Parse(bookingId));
            booking.HasOpenDispute = open;
            await db.SaveChangesAsync();
        });

    private Task<Booking> StoredAsync(string bookingId) =>
        _factory.WithDbValueAsync(db => db.Set<Booking>().AsNoTracking().SingleAsync(b => b.PublicId == Guid.Parse(bookingId)));

    private async Task<Guid> PaymentIdAsync(string bookingId)
    {
        var booking = await StoredAsync(bookingId);
        return await _factory.WithDbValueAsync(db => db.Set<Payment>()
            .Where(p => p.BookingId == booking.Id && p.Purpose == PaymentPurpose.BookingPayment)
            .OrderByDescending(p => p.Id).Select(p => p.PublicId).FirstAsync());
    }

    private async Task<(TestProvider Worker, string BookingId, Guid PaymentId)> PaidOnlineJobAsync()
    {
        _world = await BookingTestWorld.CreateAsync(_factory);
        await _world.SetCommissionAsync(10);
        var customer = await _world.CustomerAsync();
        var worker = await _world.WorkerAsync();
        var bookingId = await SubmittedJobAsync(customer, worker, "Online");
        var code = (await Json(await _client.Get(customer.Account, Booking(bookingId) + "/otp/completion")))
            .GetProperty("code").GetString();
        Assert.Equal(HttpStatusCode.OK, (await _client.Post(worker.Account, Booking(bookingId) + "/verify-completion",
            new { code })).StatusCode);
        var started = await Json(await _client.Post(customer.Account, "/api/v1/payments/initiate",
            new { bookingId, purpose = "BookingPayment", returnUrl = ReturnUrl }));
        Gateway.Finish(started.GetProperty("launch").GetProperty("url").GetString()!.Split('/')[^1], "pay");
        var paymentId = started.GetProperty("paymentPublicId").GetString()!;
        var verified = await Json(await _client.Post(customer.Account, $"/api/v1/payments/{paymentId}/verify",
            new { attemptId = started.GetProperty("attemptId").GetString() }));
        Assert.Equal("Paid", verified.GetProperty("status").GetString());
        return (worker, bookingId, Guid.Parse(paymentId));
    }

    private async Task<string> SubmittedJobAsync(TestCustomer customer, TestProvider worker, string method)
    {
        var request = JsonSerializer.SerializeToElement(_world!.Request(customer, worker, await _world.TomorrowAsync("10:00")));
        var body = JsonSerializer.Deserialize<Dictionary<string, object?>>(request.GetRawText())!;
        body["paymentMethod"] = method;
        var bookingId = await _client.BookAsync(customer, body);
        await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { });
        await _client.Post(worker.Account, Booking(bookingId) + "/start-travel", new { });
        var arrival = (await Json(await _client.Get(customer.Account, Booking(bookingId) + "/otp/arrival")))
            .GetProperty("code").GetString();
        await _client.Post(worker.Account, Booking(bookingId) + "/verify-arrival", new { code = arrival });
        await _client.Post(worker.Account, Booking(bookingId) + "/start-work", new { });
        var submitted = await _client.Post(worker.Account, Booking(bookingId) + "/submit-work", new { notes = "Fixed the tap." });
        Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        return bookingId;
    }
}
