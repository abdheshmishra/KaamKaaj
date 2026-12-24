using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkerMarketplace.Application.Payments;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Payments;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Infrastructure.Payments;
using WorkerMarketplace.Tests.Bookings;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;
using static WorkerMarketplace.Core.Payments.LedgerAccountType;
using static WorkerMarketplace.Tests.Bookings.BookingApi;

namespace WorkerMarketplace.Tests.Payments;

/// <summary>
/// Weekly payouts and settlements for staff (step 9.6, D-110): a Friday–Thursday Draft built from the ledger, holds
/// (open dispute, account under review, no account), approve, record transfers (L-8 + L-9 per booking), failures
/// reversed and carried over, closing, cash commission settlements (L-10) and payout-account review.
/// Real SQL Server, rolled back.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class PayoutTests : IDisposable
{
    private const string Runs = "/api/v1/admin/payouts/runs";
    private const string Accounts = "/api/v1/admin/payout-accounts";
    private const string ReturnUrl = "http://localhost:5173/bookings/pay-return";
    private static readonly object Reason = new { text = "Checked against the provider balances." };

    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;
    private BookingTestWorld? _world;
    private TestCustomer? _customer;

    public PayoutTests()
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
    public async Task A_week_is_prepared_approved_paid_failed_and_closed_with_balanced_books()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "payments.view", "payouts.manage");
        var viewer = await TestAccounts.StaffAsync(_factory, "payments.view");
        var worker = await WorkerAsync();
        var online = await OnlineJobAsync(worker, "10:00");
        var cash = await CashJobAsync(worker, "14:00");
        await AccountAcceptedAsync(admin, worker);
        var (start, end) = LastWeek();

        var monday = await _client.Post(admin, Runs, new { periodStart = Day(start.AddDays(3)), periodEnd = Day(end.AddDays(3)) });
        var byViewer = await _client.Post(viewer, Runs, new { periodStart = Day(start), periodEnd = Day(end) });
        var created = await _client.Post(admin, Runs, new { periodStart = Day(start), periodEnd = Day(end) });
        var run = (await Json(created)).GetProperty("runPublicId").GetString()!;
        var again = await _client.Post(admin, Runs, new { periodStart = Day(start), periodEnd = Day(end) });
        var detail = await _client.Get(admin, $"{Runs}/{run}");
        var detailBody = await Json(detail);
        var line = LineOf(detailBody, worker);

        Assert.Equal("PAYOUT_PERIOD_INVALID", await Code(monday));
        Assert.Equal(HttpStatusCode.Forbidden, byViewer.StatusCode);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal("PAYOUT_RUN_EXISTS", await Code(again));
        Assert.Equal((540m, 60m, 0m, 480m), (line.GetProperty("grossPayable").GetDecimal(),
            line.GetProperty("cashCommissionDeducted").GetDecimal(), line.GetProperty("refundRecoveryDeducted").GetDecimal(),
            line.GetProperty("amount").GetDecimal()));
        Assert.Equal("Pending", line.GetProperty("status").GetString());
        Assert.Equal("•••• 4821", line.GetProperty("account").GetProperty("accountNumberMasked").GetString());

        var total = detailBody.GetProperty("totalAmount").GetDecimal();
        var wrongTotal = await Approve(admin, run, total + 1, detail.Headers.ETag?.Tag);
        var approved = await Approve(admin, run, total, detail.Headers.ETag?.Tag);
        var lineId = line.GetProperty("payoutPublicId").GetString()!;
        var paid = await Transfer(admin, run, lineId, await LineEtagAsync(admin, run, worker));
        var paidTwice = await Transfer(admin, run, lineId, await LineEtagAsync(admin, run, worker));
        var earnings = await Json(await _client.Get(worker.Account, "/api/v1/provider/earnings"));
        var providerPayouts = await Json(await _client.Get(worker.Account, "/api/v1/provider/payouts"));
        var payoutDetail = await Json(await _client.Get(worker.Account, $"/api/v1/provider/payouts/{lineId}"));

        Assert.Equal("TOTAL_CHANGED", await Code(wrongTotal));
        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
        Assert.Equal(HttpStatusCode.OK, paid.StatusCode);
        Assert.Equal("INVALID_STATE_TRANSITION", await Code(paidTwice));
        Assert.Equal("IncludedInPayout", RowOf(earnings, online).GetProperty("payoutStatus").GetString());
        Assert.Equal("Settled", RowOf(earnings, cash).GetProperty("payoutStatus").GetString());
        Assert.Equal("Paid", providerPayouts.GetProperty("items")[0].GetProperty("status").GetString());
        Assert.Equal(540m, Assert.Single(payoutDetail.GetProperty("lines").EnumerateArray()).GetProperty("net").GetDecimal());
        Assert.Equal(0m, await BalanceAsync(ProviderPayable, worker.Provider.Id));
        Assert.Equal(0m, await BalanceAsync(ProviderCashCommissionDue, worker.Provider.Id));
        await AssertBalancedAsync(worker.Provider.Id);

        // The bank returned it: reversed, owed again, and the next run would carry it.
        var failed = await _client.SendAsync(admin, HttpMethod.Post, $"{Runs}/{run}/lines/{lineId}/mark-failed",
            new { reason = new { text = "Bank returned the transfer: account closed." } }, idempotencyKey: true,
            ifMatch: await LineEtagAsync(admin, run, worker));
        var afterFail = await Json(await _client.Get(worker.Account, "/api/v1/provider/earnings"));
        Assert.True((await Json(failed)).GetProperty("carriesOver").GetBoolean());
        Assert.Equal(-540m, await BalanceAsync(ProviderPayable, worker.Provider.Id));
        Assert.Equal(60m, await BalanceAsync(ProviderCashCommissionDue, worker.Provider.Id));
        Assert.Equal("Pending", RowOf(afterFail, online).GetProperty("payoutStatus").GetString());
        Assert.Equal("CommissionOwed", RowOf(afterFail, cash).GetProperty("payoutStatus").GetString());
        await AssertBalancedAsync(worker.Provider.Id);

        // Other providers' lines in the shared database are failed too, so the run can close.
        foreach (var other in (await Json(await _client.Get(admin, $"{Runs}/{run}"))).GetProperty("lines").EnumerateArray()
                     .Where(l => l.GetProperty("status").GetString() == "Pending"))
        {
            await _client.SendAsync(admin, HttpMethod.Post,
                $"{Runs}/{run}/lines/{other.GetProperty("payoutPublicId").GetString()}/mark-failed",
                new { reason = Reason }, idempotencyKey: true, ifMatch: other.GetProperty("etag").GetString());
        }

        var runEtag = (await _client.Get(admin, $"{Runs}/{run}")).Headers.ETag?.Tag;
        var closed = await Json(await _client.SendAsync(admin, HttpMethod.Post, $"{Runs}/{run}/mark-paid", new { },
            idempotencyKey: true, ifMatch: runEtag));
        Assert.Equal("PartlyFailed", closed.GetProperty("status").GetString());
    }

    /// <summary>
    /// Phase 9 exit check (step 9.10, D-104): one worker's week — two online jobs and a cash job, a refund the platform
    /// pays for, the payment company's report compared, then the week's payout. Nothing is left unexplained, nothing
    /// is still owed and every journal in the books balances.
    /// </summary>
    [DatabaseFact]
    public async Task A_full_week_of_cash_and_online_jobs_a_refund_reconciliation_and_a_payout_balances()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "payments.view", "payouts.manage", "refunds.approve",
            "payments.reconcile");
        var gateway = _factory.Services.GetRequiredService<TestPaymentGateway>();
        gateway.KnownSinceUtc = DateTime.MinValue;
        var worker = await WorkerAsync();
        var first = await OnlineJobAsync(worker, "09:00");
        var second = await OnlineJobAsync(worker, "11:00");
        var cash = await CashJobAsync(worker, "14:00");
        await AccountAcceptedAsync(admin, worker);

        // A refund of 100 on the second job, at the platform's cost: the worker keeps the full amount.
        var secondPayment = await PaymentIdAsync(second);
        Guid refund;
        using (var scope = _factory.Services.CreateScope())
        {
            refund = (await scope.ServiceProvider.GetRequiredService<RefundService>()
                .RequestAsync(secondPayment, 100, FaultParty.Platform, null, "Exit check refund", default)).PublicId;
        }

        var refundEtag = (await _client.Get(admin, $"/api/v1/admin/refunds/{refund}")).Headers.ETag?.Tag;
        var refunded = await Json(await _client.SendAsync(admin, HttpMethod.Post, $"/api/v1/admin/refunds/{refund}/approve",
            new { reason = Reason }, idempotencyKey: true, ifMatch: refundEtag));
        Assert.Equal("Processed", refunded.GetProperty("status").GetString());

        // The company's report for today lists both online payments as made: no difference for either.
        var today = Today();
        var compared = await Json(await _client.Post(admin, "/api/v1/admin/payments/reconciliation/run",
            new { date = Day(today) }));
        Assert.True(compared.GetProperty("reportReceived").GetBoolean());
        var ours = new[] { (await PaymentIdAsync(first)).ToString(), secondPayment.ToString() };
        var differences = await Json(await _client.Get(admin,
            $"/api/v1/admin/payments/reconciliation?date={Day(today)}&pageSize=100"));
        Assert.DoesNotContain(differences.GetProperty("items").EnumerateArray(), i =>
            i.TryGetProperty("paymentPublicId", out var p) && p.ValueKind == JsonValueKind.String
            && ours.Contains(p.GetString()));

        // Last week's payout: 2 × 540 for the online jobs, less the 60 commission owed on the cash job.
        var (start, end) = LastWeek();
        var created = await Json(await _client.Post(admin, Runs, new { periodStart = Day(start), periodEnd = Day(end) }));
        var run = created.GetProperty("runPublicId").GetString()!;
        var detail = await _client.Get(admin, $"{Runs}/{run}");
        var detailBody = await Json(detail);
        var line = LineOf(detailBody, worker);
        Assert.Equal((1080m, 60m, 0m, 1020m), (line.GetProperty("grossPayable").GetDecimal(),
            line.GetProperty("cashCommissionDeducted").GetDecimal(), line.GetProperty("refundRecoveryDeducted").GetDecimal(),
            line.GetProperty("amount").GetDecimal()));
        var total = detailBody.GetProperty("totalAmount").GetDecimal();
        Assert.Equal(HttpStatusCode.OK, (await Approve(admin, run, total, detail.Headers.ETag?.Tag)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Transfer(admin, run, line.GetProperty("payoutPublicId").GetString()!,
            await LineEtagAsync(admin, run, worker))).StatusCode);

        var earnings = await Json(await _client.Get(worker.Account, "/api/v1/provider/earnings"));
        Assert.Equal("IncludedInPayout", RowOf(earnings, first).GetProperty("payoutStatus").GetString());
        Assert.Equal("IncludedInPayout", RowOf(earnings, second).GetProperty("payoutStatus").GetString());
        Assert.Equal("Settled", RowOf(earnings, cash).GetProperty("payoutStatus").GetString());
        Assert.Equal(0m, await BalanceAsync(ProviderPayable, worker.Provider.Id));
        Assert.Equal(0m, await BalanceAsync(ProviderCashCommissionDue, worker.Provider.Id));
        await AssertBalancedAsync(worker.Provider.Id);
        using (var scope = _factory.Services.CreateScope())
        {
            Assert.Empty(await scope.ServiceProvider.GetRequiredService<LedgerCheck>().FindUnbalancedJournalsAsync(default));
        }
    }

    [DatabaseFact]
    public async Task Lines_are_held_for_disputes_and_account_review_and_released_by_acceptance()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "payments.view", "payouts.manage");
        var reviewing = await WorkerAsync();
        await OnlineJobAsync(reviewing, "10:00");
        await SaveAccountAsync(reviewing);
        var disputed = await WorkerAsync();
        var disputedJob = await OnlineJobAsync(disputed, "10:00");
        await SaveAccountAsync(disputed);
        await AcceptViaApiAsync(admin, disputed);
        await SetDisputeAsync(disputedJob, true);
        var noAccount = await WorkerAsync();
        await OnlineJobAsync(noAccount, "10:00");
        var later = await WorkerAsync();
        var laterJob = await OnlineJobAsync(later, "10:00");
        await SaveAccountAsync(later);
        await AcceptViaApiAsync(admin, later);
        var (start, end) = LastWeek();

        var run = (await Json(await _client.Post(admin, Runs, new { periodStart = Day(start), periodEnd = Day(end) })))
            .GetProperty("runPublicId").GetString()!;
        var detail = await Json(await _client.Get(admin, $"{Runs}/{run}"));
        Assert.Equal("AccountUnderReview", LineOf(detail, reviewing).GetProperty("holdReason").GetString());
        Assert.Equal("OpenDispute", LineOf(detail, disputed).GetProperty("holdReason").GetString());
        Assert.Equal("NoPayoutAccount", LineOf(detail, noAccount).GetProperty("holdReason").GetString());
        Assert.Equal("Pending", LineOf(detail, later).GetProperty("status").GetString());

        var accepted = await Json(await AcceptViaApiAsync(admin, reviewing));
        var released = await Json(await _client.Get(admin, $"{Runs}/{run}"));
        Assert.Equal(1, accepted.GetProperty("releasedHeldLines").GetInt32());
        Assert.Equal("Pending", LineOf(released, reviewing).GetProperty("status").GetString());

        // Approved, then things change before the transfer: a new account, a new dispute.
        var etag = (await _client.Get(admin, $"{Runs}/{run}")).Headers.ETag?.Tag;
        Assert.Equal(HttpStatusCode.OK, (await Approve(admin, run, released.GetProperty("totalAmount").GetDecimal(), etag)).StatusCode);
        await SaveAccountAsync(reviewing, "99887766551234", changing: true);
        await SetDisputeAsync(laterJob, true);
        var underReview = await Transfer(admin, run, LineOf(released, reviewing).GetProperty("payoutPublicId").GetString()!,
            await LineEtagAsync(admin, run, reviewing));
        var nowDisputed = await Transfer(admin, run, LineOf(released, later).GetProperty("payoutPublicId").GetString()!,
            await LineEtagAsync(admin, run, later));
        var after = await Json(await _client.Get(admin, $"{Runs}/{run}"));

        Assert.Equal("PAYOUT_ACCOUNT_UNDER_REVIEW", await Code(underReview));
        Assert.Equal("DISPUTE_OPEN", await Code(nowDisputed));
        Assert.Equal("Held", LineOf(after, reviewing).GetProperty("status").GetString());
        Assert.Equal("Held", LineOf(after, later).GetProperty("status").GetString());
        Assert.Equal(0m, await BalanceAsync(PaymentClearing, null) - await ClearingWithoutPayoutsAsync()); // nothing paid
    }

    [DatabaseFact]
    public async Task Cash_commission_is_settled_accounts_can_be_rejected_and_balances_match_the_ledger()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "payments.view", "payouts.manage");
        var worker = await WorkerAsync();
        var cash = await CashJobAsync(worker, "14:00");
        await SaveAccountAsync(worker);
        var pendingEtag = await AccountEtagAsync(admin, worker);
        var noReason = await _client.SendAsync(admin, HttpMethod.Post, $"{Accounts}/{await AccountIdAsync(worker)}/reject",
            new { reason = new { text = "" } }, idempotencyKey: true, ifMatch: pendingEtag);
        var rejected = await _client.SendAsync(admin, HttpMethod.Post, $"{Accounts}/{await AccountIdAsync(worker)}/reject",
            new { reason = new { text = "The holder name is not yours. Please add your own account." } },
            idempotencyKey: true, ifMatch: pendingEtag);
        var rejectAgain = await _client.SendAsync(admin, HttpMethod.Post, $"{Accounts}/{await AccountIdAsync(worker)}/accept",
            new { reason = Reason }, idempotencyKey: true, ifMatch: (await Json(await _client.Get(admin, $"{Accounts}?status=Rejected")))
                .GetProperty("items").EnumerateArray().Last().GetProperty("etag").GetString());
        var providerView = await Json(await _client.Get(worker.Account, "/api/v1/provider/payout-account"));

        var tooMuch = await _client.Post(admin, "/api/v1/admin/payouts/settlements", Settlement(worker, 70));
        var settled = await _client.Post(admin, "/api/v1/admin/payouts/settlements", Settlement(worker, 60));
        var overview = await Json(await _client.Get(admin, "/api/v1/admin/payouts/settlements"));
        var balances = await Json(await _client.Get(admin, "/api/v1/admin/payouts/balances?pageSize=100"));
        var statement = await Json(await _client.Get(admin, $"/api/v1/admin/payouts/balances/{worker.Provider.PublicId}"));
        var earnings = await Json(await _client.Get(worker.Account, "/api/v1/provider/earnings"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, noReason.StatusCode);
        Assert.Equal("Rejected", (await Json(rejected)).GetProperty("status").GetString());
        Assert.Equal("INVALID_STATE_TRANSITION", await Code(rejectAgain));
        Assert.Equal("The holder name is not yours. Please add your own account.",
            providerView.GetProperty("lastRejected").GetProperty("rejectionReason").GetString());
        Assert.Equal("AMOUNT_EXCEEDS_OWED", await Code(tooMuch));
        Assert.Equal(HttpStatusCode.Created, settled.StatusCode);
        Assert.Equal(0m, (await Json(settled)).GetProperty("remainingOwed").GetDecimal());
        Assert.DoesNotContain(overview.GetProperty("owed").EnumerateArray(),
            o => o.GetProperty("providerPublicId").GetString() == worker.Provider.PublicId.ToString());
        Assert.Contains(overview.GetProperty("settlements").EnumerateArray(), s => s.GetProperty("method").GetString() == "CashAtOffice");
        var balance = balances.GetProperty("items").EnumerateArray()
            .Single(b => b.GetProperty("providerPublicId").GetString() == worker.Provider.PublicId.ToString());
        Assert.Equal(0m, balance.GetProperty("cashCommissionOwed").GetDecimal());
        Assert.Equal("Missing", balance.GetProperty("payoutAccountStatus").GetString());
        Assert.Equal(earnings.GetProperty("items").GetRawText(), statement.GetProperty("items").GetRawText());
        Assert.Equal("Settled", RowOf(earnings, cash).GetProperty("payoutStatus").GetString());
        Assert.Equal(0m, await BalanceAsync(ProviderCashCommissionDue, worker.Provider.Id));
    }

    /// <summary>
    /// Phase 10 exit check (D-114): one dispute traced end to end through the admin endpoints — the customer's problem
    /// report opens a case and holds the provider's money, the admin resolves it with a refund the provider is at fault
    /// for, the refund is approved, the hold is lifted, the next payout takes the provider's share back, the payout is
    /// made and closed, and every journal balances.
    /// </summary>
    [DatabaseFact]
    public async Task A_dispute_is_traced_from_problem_report_to_a_paid_out_week_with_balanced_books()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "payments.view", "payouts.manage", "refunds.approve",
            "disputes.view", "disputes.resolve");
        var worker = await WorkerAsync();
        var job = await OnlineJobAsync(worker, "10:00");
        await AccountAcceptedAsync(admin, worker);

        // 1. Problem report → dispute case; the job's money is held.
        var reported = await _client.Post(_customer!.Account, Booking(job) + "/report-problem",
            new { categoryCode = "work-not-completed", description = "The tap leaks again since this morning." });
        Assert.Equal(HttpStatusCode.OK, reported.StatusCode);
        var caseId = (await Json(reported)).GetProperty("case").GetProperty("publicId").GetGuid();
        var held = await BalanceOfAsync(admin, worker);
        Assert.Equal(540m, held.GetProperty("heldForDispute").GetDecimal());

        // 2. Resolved with a Rs. 200 refund the provider is at fault for (they bear 180, the platform's 20 commission is given back).
        var caseEtag = (await _client.Get(admin, $"/api/v1/admin/cases/{caseId}")).Headers.ETag!.Tag.Trim('"');
        var resolved = await _client.SendAsync(admin, HttpMethod.Post, $"/api/v1/admin/cases/{caseId}/resolve", new
        {
            outcomes = new object[] { new { outcome = "PartialRefund", amount = 200m, faultParty = "Provider" } },
            reasonToParties = "The leak came back; Rs. 200 is refunded.",
        }, idempotencyKey: true, ifMatch: caseEtag);
        Assert.Equal(HttpStatusCode.OK, resolved.StatusCode);
        var refundId = (await Json(resolved)).GetProperty("refunds")[0].GetProperty("refundPublicId").GetString()!;

        // 3. The refund is approved and sent back through the payment company.
        var refundEtag = (await _client.Get(admin, $"/api/v1/admin/refunds/{refundId}")).Headers.ETag?.Tag;
        var refunded = await Json(await _client.SendAsync(admin, HttpMethod.Post, $"/api/v1/admin/refunds/{refundId}/approve",
            new { reason = Reason }, idempotencyKey: true, ifMatch: refundEtag));
        Assert.Equal("Processed", refunded.GetProperty("status").GetString());

        // 4. The hold is lifted; the provider's share of the refund waits to be taken from the next payout.
        var released = await BalanceOfAsync(admin, worker);
        Assert.Equal(0m, released.GetProperty("heldForDispute").GetDecimal());
        Assert.Equal(180m, released.GetProperty("refundRecoveryPending").GetDecimal());

        // 5. Last week's payout pays 540 less the 180 recovered, is approved, transferred and closed.
        var (start, end) = LastWeek();
        var run = (await Json(await _client.Post(admin, Runs, new { periodStart = Day(start), periodEnd = Day(end) })))
            .GetProperty("runPublicId").GetString()!;
        var detail = await _client.Get(admin, $"{Runs}/{run}");
        var detailBody = await Json(detail);
        var line = LineOf(detailBody, worker);
        Assert.Equal("Pending", line.GetProperty("status").GetString());
        Assert.Equal((540m, 180m, 360m), (line.GetProperty("grossPayable").GetDecimal(),
            line.GetProperty("refundRecoveryDeducted").GetDecimal(), line.GetProperty("amount").GetDecimal()));
        Assert.Equal(HttpStatusCode.OK, (await Approve(admin, run, detailBody.GetProperty("totalAmount").GetDecimal(),
            detail.Headers.ETag?.Tag)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Transfer(admin, run, line.GetProperty("payoutPublicId").GetString()!,
            await LineEtagAsync(admin, run, worker))).StatusCode);
        foreach (var other in (await Json(await _client.Get(admin, $"{Runs}/{run}"))).GetProperty("lines").EnumerateArray()
                     .Where(l => l.GetProperty("status").GetString() == "Pending"))
        {
            await _client.SendAsync(admin, HttpMethod.Post,
                $"{Runs}/{run}/lines/{other.GetProperty("payoutPublicId").GetString()}/mark-failed",
                new { reason = Reason }, idempotencyKey: true, ifMatch: other.GetProperty("etag").GetString());
        }

        var closeEtag = (await _client.Get(admin, $"{Runs}/{run}")).Headers.ETag?.Tag;
        var closed = await _client.SendAsync(admin, HttpMethod.Post, $"{Runs}/{run}/mark-paid", new { },
            idempotencyKey: true, ifMatch: closeEtag);
        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);

        // 6. Nothing is owed either way and the books balance.
        var after = await BalanceOfAsync(admin, worker);
        Assert.Equal(0m, after.GetProperty("refundRecoveryPending").GetDecimal());
        Assert.Equal(0m, await BalanceAsync(ProviderPayable, worker.Provider.Id));
        await AssertBalancedAsync(worker.Provider.Id);
        using var scope = _factory.Services.CreateScope();
        Assert.Empty(await scope.ServiceProvider.GetRequiredService<LedgerCheck>().FindUnbalancedJournalsAsync(default));
    }

    /// <summary>D-123: a draft run whose amounts changed can be cancelled and the week prepared again; an approved one can't.</summary>
    [DatabaseFact]
    public async Task A_draft_run_is_cancelled_with_a_reason_and_the_week_prepared_again()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "payments.view", "payouts.manage");
        var worker = await WorkerAsync();
        await OnlineJobAsync(worker, "10:00");
        await AccountAcceptedAsync(admin, worker);
        var (start, end) = LastWeek();
        var week = new { periodStart = Day(start), periodEnd = Day(end) };
        var first = (await Json(await _client.Post(admin, Runs, week))).GetProperty("runPublicId").GetString()!;
        var etag = (await _client.Get(admin, $"{Runs}/{first}")).Headers.ETag?.Tag;

        var noReason = await _client.SendAsync(admin, HttpMethod.Post, $"{Runs}/{first}/cancel", new { reason = new { text = "" } },
            idempotencyKey: true, ifMatch: etag);
        var stale = await _client.SendAsync(admin, HttpMethod.Post, $"{Runs}/{first}/cancel", new { reason = Reason },
            idempotencyKey: true, ifMatch: "\"AAAAAAAAAAA=\"");
        var cancelled = await _client.SendAsync(admin, HttpMethod.Post, $"{Runs}/{first}/cancel", new { reason = Reason },
            idempotencyKey: true, ifMatch: etag);
        var afterCancel = await Json(await _client.Get(admin, $"{Runs}/{first}"));
        var again = await _client.Post(admin, Runs, week);
        var second = (await Json(again)).GetProperty("runPublicId").GetString()!;
        var detail = await _client.Get(admin, $"{Runs}/{second}");
        var total = (await Json(detail)).GetProperty("totalAmount").GetDecimal();
        Assert.Equal(HttpStatusCode.OK, (await Approve(admin, second, total, detail.Headers.ETag?.Tag)).StatusCode);
        var approvedCancel = await _client.SendAsync(admin, HttpMethod.Post, $"{Runs}/{second}/cancel", new { reason = Reason },
            idempotencyKey: true, ifMatch: (await _client.Get(admin, $"{Runs}/{second}")).Headers.ETag?.Tag);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, noReason.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        Assert.Equal("Cancelled", (await Json(cancelled)).GetProperty("status").GetString());
        Assert.Equal("Cancelled", afterCancel.GetProperty("status").GetString());
        Assert.Equal(0, afterCancel.GetProperty("lines").GetArrayLength());
        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
        Assert.NotEqual(first, second);
        Assert.Equal("Pending", LineOf(await Json(await _client.Get(admin, $"{Runs}/{second}")), worker).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Conflict, approvedCancel.StatusCode);
        Assert.Equal(1, await _factory.WithDbValueAsync(db => db.Set<WorkerMarketplace.Core.Operations.AuditLog>()
            .CountAsync(a => a.Action == "payout-run.cancel" && a.EntityId == first)));
        await AssertBalancedAsync(worker.Provider.Id);
    }

    // ---------- helpers ----------

    private async Task<JsonElement> BalanceOfAsync(TestAccount admin, TestProvider worker) =>
        (await Json(await _client.Get(admin, "/api/v1/admin/payouts/balances?pageSize=100"))).GetProperty("items")
        .EnumerateArray().Single(b => b.GetProperty("providerPublicId").GetString() == worker.Provider.PublicId.ToString());

    private object Settlement(TestProvider worker, decimal amount) => new
    {
        providerId = worker.Provider.PublicId, amount, method = "CashAtOffice", reference = "OFFICE-RCPT-17",
        receivedOn = Day(Today()),
    };

    private DateOnly Today() => DateOnly.FromDateTime(_factory.Clock.UtcNow.UtcDateTime.AddHours(5).AddMinutes(45));

    /// <summary>The last Friday–Thursday week that has ended.</summary>
    private (DateOnly Start, DateOnly End) LastWeek()
    {
        var today = Today();
        var start = today.AddDays(-(((int)today.DayOfWeek - (int)DayOfWeek.Friday + 7) % 7) - 7);
        return (start, start.AddDays(6));
    }

    private static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private static JsonElement LineOf(JsonElement run, TestProvider worker) =>
        run.GetProperty("lines").EnumerateArray().Single(l =>
            l.GetProperty("provider").GetProperty("providerPublicId").GetString() == worker.Provider.PublicId.ToString());

    private static JsonElement RowOf(JsonElement earnings, string bookingId) =>
        earnings.GetProperty("items").EnumerateArray().Single(r => r.GetProperty("bookingPublicId").GetString() == bookingId);

    private async Task<string?> LineEtagAsync(TestAccount admin, string run, TestProvider worker) =>
        LineOf(await Json(await _client.Get(admin, $"{Runs}/{run}")), worker).GetProperty("etag").GetString();

    private Task<HttpResponseMessage> Approve(TestAccount admin, string run, decimal total, string? etag) =>
        _client.SendAsync(admin, HttpMethod.Post, $"{Runs}/{run}/approve", new { confirmTotal = total, reason = Reason },
            idempotencyKey: true, ifMatch: etag);

    private Task<HttpResponseMessage> Transfer(TestAccount admin, string run, string line, string? etag) =>
        _client.SendAsync(admin, HttpMethod.Post, $"{Runs}/{run}/lines/{line}/record-transfer",
            new { transferReference = "NIBL-88213", transferDate = Day(Today()) }, idempotencyKey: true, ifMatch: etag);

    private async Task<TestProvider> WorkerAsync()
    {
        if (_world is null)
        {
            _world = await BookingTestWorld.CreateAsync(_factory);
            await _world.SetCommissionAsync(10);
            _customer = await _world.CustomerAsync();
        }

        return await _world.WorkerAsync();
    }

    private async Task SaveAccountAsync(TestProvider worker, string number = "01234567894821", bool changing = false)
    {
        var etag = changing ? (await _client.Get(worker.Account, "/api/v1/provider/payout-account")).Headers.ETag?.Tag : null;
        var saved = await _client.SendAsync(worker.Account, HttpMethod.Put, "/api/v1/provider/payout-account", new
        {
            method = "BankTransfer", accountHolderName = "Test Worker", bankOrWalletName = "Nabil Bank", accountNumber = number,
        }, idempotencyKey: true, ifMatch: etag,
            headers: changing ? null : new Dictionary<string, string> { ["If-None-Match"] = "*" });
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
    }

    private async Task AccountAcceptedAsync(TestAccount admin, TestProvider worker)
    {
        await SaveAccountAsync(worker);
        Assert.Equal(HttpStatusCode.OK, (await AcceptViaApiAsync(admin, worker)).StatusCode);
    }

    private async Task<HttpResponseMessage> AcceptViaApiAsync(TestAccount admin, TestProvider worker) =>
        await _client.SendAsync(admin, HttpMethod.Post, $"{Accounts}/{await AccountIdAsync(worker)}/accept",
            new { reason = Reason }, idempotencyKey: true, ifMatch: await AccountEtagAsync(admin, worker));

    private Task<Guid> AccountIdAsync(TestProvider worker) =>
        _factory.WithDbValueAsync(db => db.Set<PayoutAccount>().Where(a => a.ProviderId == worker.Provider.Id)
            .OrderByDescending(a => a.Id).Select(a => a.PublicId).FirstAsync());

    private async Task<string?> AccountEtagAsync(TestAccount admin, TestProvider worker)
    {
        var id = (await AccountIdAsync(worker)).ToString();
        var list = await Json(await _client.Get(admin, $"{Accounts}?pageSize=100"));
        return list.GetProperty("items").EnumerateArray()
            .Single(a => a.GetProperty("payoutAccountPublicId").GetString() == id).GetProperty("etag").GetString();
    }

    private async Task<decimal> BalanceAsync(LedgerAccountType type, long? providerId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<Ledger>().BalanceAsync(type, providerId, default);
    }

    private Task<decimal> ClearingWithoutPayoutsAsync() =>
        _factory.WithDbValueAsync(db => (from e in db.Set<LedgerEntry>()
                                         join a in db.Set<LedgerAccount>() on e.AccountId equals a.Id
                                         where a.AccountType == PaymentClearing && e.PayoutId == null
                                         select e.Debit - e.Credit).SumAsync());

    private Task AssertBalancedAsync(long providerId) =>
        _factory.WithDbAsync(async db =>
        {
            var journals = await (from e in db.Set<LedgerEntry>()
                                  join a in db.Set<LedgerAccount>() on e.AccountId equals a.Id
                                  where a.ProviderId == providerId
                                  select e.JournalId).Distinct().ToListAsync();
            var unbalanced = await db.Set<LedgerEntry>().Where(e => journals.Contains(e.JournalId))
                .GroupBy(e => e.JournalId).CountAsync(g => g.Sum(e => e.Debit) != g.Sum(e => e.Credit));
            Assert.Equal(0, unbalanced);
        });

    private Task<Guid> PaymentIdAsync(string bookingId) =>
        _factory.WithDbValueAsync(db => (from p in db.Set<Payment>()
                                         join b in db.Set<Booking>() on p.BookingId equals b.Id
                                         where b.PublicId == Guid.Parse(bookingId) && p.PaidAt != null
                                         select p.PublicId).SingleAsync());

    private Task SetDisputeAsync(string bookingId, bool open) =>
        _factory.WithDbAsync(async db =>
        {
            (await db.Set<Booking>().SingleAsync(b => b.PublicId == Guid.Parse(bookingId))).HasOpenDispute = open;
            await db.SaveChangesAsync();
        });

    /// <summary>Paid items are dated inside last week, so last week's run carries them.</summary>
    private Task BackdateAsync(string bookingId) =>
        _factory.WithDbAsync(async db =>
        {
            var paidAt = LastWeek().Start.AddDays(2).ToDateTime(new TimeOnly(6, 0));
            var booking = await db.Set<Booking>().SingleAsync(b => b.PublicId == Guid.Parse(bookingId));
            foreach (var item in await db.Set<Payment>().Where(p => p.BookingId == booking.Id && p.PaidAt != null).ToListAsync())
            {
                item.PaidAt = paidAt;
            }

            await db.SaveChangesAsync();
        });

    private async Task<string> OnlineJobAsync(TestProvider worker, string time)
    {
        var bookingId = await SubmittedJobAsync(worker, "Online", time);
        var code = (await Json(await _client.Get(_customer!.Account, Booking(bookingId) + "/otp/completion")))
            .GetProperty("code").GetString();
        Assert.Equal(HttpStatusCode.OK,
            (await _client.Post(worker.Account, Booking(bookingId) + "/verify-completion", new { code })).StatusCode);
        var started = await Json(await _client.Post(_customer.Account, "/api/v1/payments/initiate",
            new { bookingId, purpose = "BookingPayment", returnUrl = ReturnUrl }));
        _factory.Services.GetRequiredService<TestPaymentGateway>()
            .Finish(started.GetProperty("launch").GetProperty("url").GetString()!.Split('/')[^1], "pay");
        var verified = await Json(await _client.Post(_customer.Account,
            $"/api/v1/payments/{started.GetProperty("paymentPublicId").GetString()}/verify",
            new { attemptId = started.GetProperty("attemptId").GetString() }));
        Assert.Equal("Paid", verified.GetProperty("status").GetString());
        await BackdateAsync(bookingId);
        return bookingId;
    }

    private async Task<string> CashJobAsync(TestProvider worker, string time)
    {
        var bookingId = await SubmittedJobAsync(worker, "Cash", time);
        await _client.Post(worker.Account, Booking(bookingId) + "/cash/record", new { purpose = "BookingPayment", amount = 600 });
        var confirmed = await _client.Post(_customer!.Account, Booking(bookingId) + "/confirm-completion",
            new { cashAmountConfirmed = 600 });
        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
        await BackdateAsync(bookingId);
        return bookingId;
    }

    private async Task<string> SubmittedJobAsync(TestProvider worker, string method, string time)
    {
        var request = JsonSerializer.SerializeToElement(_world!.Request(_customer!, worker, await _world.TomorrowAsync(time)));
        var body = JsonSerializer.Deserialize<Dictionary<string, object?>>(request.GetRawText())!;
        body["paymentMethod"] = method;
        var bookingId = await _client.BookAsync(_customer!, body);
        Assert.Equal(HttpStatusCode.OK, (await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { })).StatusCode);
        await _client.Post(worker.Account, Booking(bookingId) + "/start-travel", new { });
        var arrival = (await Json(await _client.Get(_customer!.Account, Booking(bookingId) + "/otp/arrival")))
            .GetProperty("code").GetString();
        await _client.Post(worker.Account, Booking(bookingId) + "/verify-arrival", new { code = arrival });
        await _client.Post(worker.Account, Booking(bookingId) + "/start-work", new { });
        Assert.Equal(HttpStatusCode.OK,
            (await _client.Post(worker.Account, Booking(bookingId) + "/submit-work", new { notes = "Fixed the tap." })).StatusCode);
        return bookingId;
    }
}
