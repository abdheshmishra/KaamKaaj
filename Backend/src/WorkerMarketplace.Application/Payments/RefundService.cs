using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Communication;
using WorkerMarketplace.Application.Discovery;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Application.Payments.Contracts;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Payments;
using WorkerMarketplace.Core.Providers;
using static WorkerMarketplace.Core.Payments.LedgerAccountType;

namespace WorkerMarketplace.Application.Payments;

/// <summary>
/// Refunds (step 9.5, D-109; API_PAYMENTS_ADMIN_SUPPORT §9): a request is made by the dispute resolution (Phase 10
/// calls <see cref="RequestAsync"/>); staff approve online ones (sent back through the payment company), record
/// manual transfers for cash-paid ones, or decline. Who bears it follows the fault (FR-PAY-017): the provider (L-6a,
/// taken from later payouts, commission given back in proportion) or the platform (L-6c). Nothing is posted while a
/// refund is only requested; a failed online refund is reversed (L-11) and can be approved again with the same
/// company key, so it never refunds twice.
/// </summary>
public sealed class RefundService(
    IAppDbContext db,
    Ledger ledger,
    IPaymentGateway gateway,
    IBookingCalendar calendar,
    AuditTrail audit,
    ICurrentUser currentUser,
    OutboxWriter outbox,
    IClock clock)
{
    public const string WrongMethod = "WRONG_REFUND_METHOD";
    public const string ExceedsRefundable = "REFUND_EXCEEDS_REFUNDABLE";
    public const string NotApplicable = "OUTCOME_NOT_APPLICABLE";

    private static readonly RefundStatus[] Counted =
        [RefundStatus.Requested, RefundStatus.Approved, RefundStatus.Processed, RefundStatus.Failed];

    /// <summary>
    /// A refund request on a paid item (the dispute resolution calls this). Online items are refunded through the
    /// payment company; cash-paid ones by a manual transfer.
    /// </summary>
    public async Task<Refund> RequestAsync(Guid paymentId, decimal amount, FaultParty faultParty, long? caseId,
        string? note, CancellationToken ct)
    {
        var found = await db.Set<Payment>().AsNoTracking().FirstOrDefaultAsync(p => p.PublicId == paymentId, ct)
                        .ConfigureAwait(false)
                    ?? throw AppException.NotFound();
        Refund? refund = null;
        await InTransactionAsync(found.BookingId, async (booking, _) =>
        {
            var item = await db.Set<Payment>().FirstAsync(p => p.Id == found.Id, ct).ConfigureAwait(false);
            refund = await AddRequestAsync(item, booking, amount, faultParty, caseId, note, ct).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
        return refund!;
    }

    /// <summary>
    /// Adds a Requested refund on a paid item to the pending changes; the caller holds the transaction and the
    /// provider lock (the dispute resolution does).
    /// </summary>
    internal async Task<Refund> AddRequestAsync(Payment item, Booking booking, decimal amount, FaultParty faultParty,
        long? caseId, string? note, CancellationToken ct)
    {
        if (item.Status is not (PaymentStatus.Paid or PaymentStatus.PartiallyRefunded))
        {
            throw new AppException(ErrorKind.BusinessRule, NotApplicable, "Only paid amounts can be refunded.");
        }

        if (amount <= 0 || decimal.Round(amount, 2) != amount
            || amount > item.Amount - await AlreadyRefundedAsync(item.Id, ct).ConfigureAwait(false))
        {
            throw new AppException(ErrorKind.BusinessRule, ExceedsRefundable,
                "The refund is more than what is left to refund.");
        }

        var refund = new Refund
        {
            PaymentId = item.Id,
            BookingId = booking.Id,
            CaseId = caseId,
            Amount = amount,
            Method = item.Method == PaymentMethod.Online ? RefundMethod.ProviderReversal : RefundMethod.ManualTransfer,
            Status = RefundStatus.Requested,
            FaultParty = faultParty,
            RecoverFromProvider = faultParty == FaultParty.Provider,
            Note = note,
        };
        db.Set<Refund>().Add(refund);
        return refund;
    }

    /// <summary>What can still be refunded on an item: its amount less refunds requested, approved or done.</summary>
    internal async Task<decimal> RefundableAsync(Payment item, CancellationToken ct) =>
        item.Amount - await AlreadyRefundedAsync(item.Id, ct).ConfigureAwait(false);

    public async Task<RefundList> ListAsync(RefundStatus? status, FaultParty? faultParty, int page, int pageSize,
        CancellationToken ct)
    {
        var query = db.Set<Refund>().AsNoTracking()
            .Where(r => (status == null || r.Status == status) && (faultParty == null || r.FaultParty == faultParty));
        var total = await query.CountAsync(ct).ConfigureAwait(false);
        var refunds = await query.OrderByDescending(r => r.Id).Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(ct).ConfigureAwait(false);
        return new RefundList(await ItemsAsync(refunds, ct).ConfigureAwait(false), page, pageSize, total);
    }

    public async Task<RefundDetail> DetailAsync(Guid refundId, CancellationToken ct)
    {
        var refund = await FindAsync(refundId, ct).ConfigureAwait(false);
        var item = await db.Set<Payment>().AsNoTracking().FirstAsync(p => p.Id == refund.PaymentId, ct)
            .ConfigureAwait(false);
        var transactions = await db.Set<PaymentTransaction>().AsNoTracking()
            .Where(t => t.PaymentId == item.Id && t.Kind == PaymentTransactionKind.Refund).OrderBy(t => t.Id)
            .Select(t => new TransactionLine(t.Kind.ToString(), t.GatewayReference, t.Status, t.Amount,
                DateTime.SpecifyKind(t.ReceivedAt, DateTimeKind.Utc)))
            .ToListAsync(ct).ConfigureAwait(false);
        var lines = await AdminPaymentService.LedgerLinesAsync(db, e => e.RefundId == refund.Id, ct).ConfigureAwait(false);
        var recovery = RecoveryAmount(refund, lines);
        var view = (await ItemsAsync([refund], ct).ConfigureAwait(false))[0];
        return new RefundDetail(view, refund.Note,
            new RefundPaymentInfo(item.PublicId, item.Purpose.ToString(), item.Amount, item.Method.ToString(),
                item.Status.ToString()),
            transactions, lines, 0, recovery)
        {
            Etag = Concurrency.ETag(refund.RowVersion),
        };
    }

    /// <summary>Approves (or, after a failure, retries) an online refund and sends it through the payment company.</summary>
    public async Task<RefundResult> ApproveAsync(Guid refundId, string? ifMatch, ReasonBlock reason, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(reason);
        var found = await FindAsync(refundId, ct).ConfigureAwait(false);
        Guid journal = default;
        string? transactionId = null;
        await InTransactionAsync(found.BookingId, async (booking, now) =>
        {
            var refund = await TrackedAsync(found.Id, ifMatch, ct).ConfigureAwait(false);
            if (refund.Status is not (RefundStatus.Requested or RefundStatus.Failed))
            {
                throw StateError(refund, "Only a requested or failed refund can be approved.");
            }

            if (refund.Method != RefundMethod.ProviderReversal)
            {
                throw new AppException(ErrorKind.Conflict, WrongMethod,
                    "This was paid in cash: record the manual transfer instead.");
            }

            RequireNoDispute(booking);
            var item = await db.Set<Payment>().AsNoTracking().FirstAsync(p => p.Id == refund.PaymentId, ct)
                .ConfigureAwait(false);
            transactionId = await db.Set<PaymentTransaction>().AsNoTracking()
                .Where(t => t.PaymentId == item.Id && t.Kind == PaymentTransactionKind.Verify && t.GatewayReference != null)
                .OrderByDescending(t => t.Id).Select(t => t.GatewayReference).FirstOrDefaultAsync(ct).ConfigureAwait(false)
                ?? throw new AppException(ErrorKind.Conflict, WrongMethod, "No paid online transaction was found.");
            journal = await PostFaultJournalAsync(refund, item, booking, ct).ConfigureAwait(false);
            refund.Status = RefundStatus.Approved;
            refund.ApprovedByUserId = currentUser.RequireUserId();
            refund.ApprovedAt = now;
            audit.Add("refund.approve", nameof(Refund), refund.PublicId.ToString(), currentUser.UserId,
                currentUser.Role ?? "Staff", after: new { refund.Amount, FaultParty = refund.FaultParty.ToString() },
                note: reason.Text?.Trim());
        }, ct).ConfigureAwait(false);

        GatewayRefund? answer = null;
        try
        {
            answer = await gateway.RefundAsync(new GatewayRefundRequest(found.PublicId, transactionId!, found.Amount), ct)
                .ConfigureAwait(false);
        }
        catch (PaymentGatewayUnavailableException)
        {
            // Treated as a failure below: the approval's journal is reversed so it can be approved again later.
        }

        Refund? done = null;
        await InTransactionAsync(found.BookingId, async (booking, now) =>
        {
            var refund = await db.Set<Refund>().FirstAsync(r => r.Id == found.Id, ct).ConfigureAwait(false);
            var item = await db.Set<Payment>().FirstAsync(p => p.Id == refund.PaymentId, ct).ConfigureAwait(false);
            if (answer is not null)
            {
                db.Set<PaymentTransaction>().Add(new PaymentTransaction
                {
                    PaymentId = item.Id,
                    Kind = PaymentTransactionKind.Refund,
                    Gateway = gateway.Name,
                    GatewayReference = answer.Processed ? answer.Reference : null,
                    Status = answer.Processed ? "Refunded" : "Failed",
                    Amount = refund.Amount,
                    PayloadJson = answer.PayloadJson,
                    ReceivedAt = now,
                });
            }

            if (answer?.Processed == true)
            {
                await ledger.PostAsync(new LedgerJournal($"L-6b online refund sent on {booking.BookingNumber}")
                    {
                        BookingId = booking.Id, PaymentId = item.Id, RefundId = refund.Id,
                    }
                    .Debit(RefundsPayable, refund.Amount).Credit(PaymentClearing, refund.Amount), ct).ConfigureAwait(false);
                await FinishAsync(refund, item, booking, now, ct).ConfigureAwait(false);
            }
            else
            {
                await ledger.ReverseAsync(journal, $"L-11 refund not sent on {booking.BookingNumber}", ct)
                    .ConfigureAwait(false);
                refund.Status = RefundStatus.Failed;
            }

            done = refund;
        }, ct).ConfigureAwait(false);

        if (answer is null)
        {
            throw PaymentErrors.GatewayDown();
        }

        return Result(done!, done!.Status.ToString(), null);
    }

    public async Task<RefundResult> DeclineAsync(Guid refundId, string? ifMatch, ReasonBlock reason, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(reason);
        var found = await FindAsync(refundId, ct).ConfigureAwait(false);
        Refund? done = null;
        await InTransactionAsync(found.BookingId, async (_, _) =>
        {
            var refund = await TrackedAsync(found.Id, ifMatch, ct).ConfigureAwait(false);
            if (refund.Status != RefundStatus.Requested)
            {
                throw StateError(refund, "Only a requested refund can be declined.");
            }

            refund.Status = RefundStatus.Declined;
            audit.Add("refund.decline", nameof(Refund), refund.PublicId.ToString(), currentUser.UserId,
                currentUser.Role ?? "Staff", after: new { Status = "Declined" }, note: reason.Text?.Trim());
            done = refund;
        }, ct).ConfigureAwait(false);
        return Result(done!, null, null);
    }

    /// <summary>A cash-paid booking's refund was sent by bank or wallet transfer: L-6a / L-6c, then L-7.</summary>
    public async Task<RefundResult> RecordManualAsync(Guid refundId, string? ifMatch, ManualRefundInput input,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var found = await FindAsync(refundId, ct).ConfigureAwait(false);
        if (input.TransferDate > SlotGrid.NepalDateOf(clock.UtcNow.UtcDateTime))
        {
            throw FieldErrors.Invalid("transferDate", "IN_FUTURE", "The transfer date can't be in the future.");
        }

        Refund? done = null;
        RefundRecovery? recovery = null;
        await InTransactionAsync(found.BookingId, async (booking, now) =>
        {
            var refund = await TrackedAsync(found.Id, ifMatch, ct).ConfigureAwait(false);
            if (refund.Status != RefundStatus.Requested)
            {
                throw StateError(refund, "Only a requested refund can be recorded.");
            }

            if (refund.Method != RefundMethod.ManualTransfer)
            {
                throw new AppException(ErrorKind.Conflict, WrongMethod,
                    "This was paid online: approve it so it goes back through the payment company.");
            }

            if (input.Amount != refund.Amount)
            {
                throw FieldErrors.Invalid("amount", "MUST_MATCH", "The amount must be the refund's amount.");
            }

            RequireNoDispute(booking);
            var item = await db.Set<Payment>().FirstAsync(p => p.Id == refund.PaymentId, ct).ConfigureAwait(false);
            var (_, commissionBack) = Split(item, booking, refund.Amount);
            await PostFaultJournalAsync(refund, item, booking, ct).ConfigureAwait(false);
            await ledger.PostAsync(new LedgerJournal($"L-7 manual refund transferred on {booking.BookingNumber}")
                {
                    BookingId = booking.Id, PaymentId = item.Id, RefundId = refund.Id,
                }
                .Debit(RefundsPayable, refund.Amount).Credit(PlatformBank, refund.Amount), ct).ConfigureAwait(false);
            refund.ManualTransferRef = input.TransferReference!.Trim();
            refund.ApprovedByUserId = currentUser.RequireUserId();
            refund.ApprovedAt = now;
            await FinishAsync(refund, item, booking, now, ct).ConfigureAwait(false);
            audit.Add("refund.record-manual", nameof(Refund), refund.PublicId.ToString(), currentUser.UserId,
                currentUser.Role ?? "Staff",
                after: new
                {
                    refund.Amount, input.TransferType, Reference = refund.ManualTransferRef, input.TransferDate,
                },
                note: input.Reason?.Text?.Trim());
            if (refund.FaultParty == FaultParty.Provider)
            {
                var provider = await db.Set<Provider>().AsNoTracking().Where(p => p.Id == booking.ProviderId)
                    .Select(p => p.DisplayName).FirstAsync(ct).ConfigureAwait(false);
                recovery = new RefundRecovery(provider, refund.Amount - commissionBack, commissionBack, "PendingRecovery");
            }

            done = refund;
        }, ct).ConfigureAwait(false);
        return Result(done!, null, recovery);
    }

    // ---------- shared ----------

    /// <summary>What the provider bears (R − Cr) and the commission given back (Cr = round(C × R / F, 2)).</summary>
    internal static (decimal ProviderShare, decimal CommissionBack) Split(Payment item, Booking booking, decimal refund)
    {
        var commission = BookingCharges.HasCommission(item.Purpose)
            ? BookingCharges.CommissionOn(item.Amount, booking.CommissionPercent)
            : 0;
        var back = item.Amount == 0 ? 0 : Math.Round(commission * refund / item.Amount, 2, MidpointRounding.AwayFromZero);
        return (refund - back, back);
    }

    private async Task<Guid> PostFaultJournalAsync(Refund refund, Payment item, Booking booking, CancellationToken ct)
    {
        var (providerShare, back) = Split(item, booking, refund.Amount);
        var journal = new LedgerJournal(refund.FaultParty == FaultParty.Provider
            ? $"L-6a refund on {booking.BookingNumber}, provider fault"
            : $"L-6c refund on {booking.BookingNumber}, platform fault")
        {
            BookingId = booking.Id, PaymentId = item.Id, RefundId = refund.Id,
        };
        if (refund.FaultParty == FaultParty.Provider)
        {
            journal.Debit(ProviderPayable, providerShare, booking.ProviderId);
        }
        else
        {
            journal.Debit(PlatformRefundExpense, providerShare);
        }

        if (back > 0)
        {
            journal.Debit(PlatformCommission, back);
        }

        journal.Credit(RefundsPayable, refund.Amount);
        return await ledger.PostAsync(journal, ct).ConfigureAwait(false);
    }

    /// <summary>The refund went out: Processed, the item partly or fully refunded, the customer told.</summary>
    private async Task FinishAsync(Refund refund, Payment item, Booking booking, DateTime now, CancellationToken ct)
    {
        refund.Status = RefundStatus.Processed;
        refund.ProcessedAt = now;
        var processed = await db.Set<Refund>().AsNoTracking()
            .Where(r => r.PaymentId == item.Id && r.Status == RefundStatus.Processed && r.Id != refund.Id)
            .SumAsync(r => r.Amount, ct).ConfigureAwait(false) + refund.Amount;
        item.Status = processed >= item.Amount ? PaymentStatus.Refunded : PaymentStatus.PartiallyRefunded;
        outbox.Add("refund.processed", new { bookingId = booking.PublicId, refundId = refund.PublicId },
            $"refund.processed:{refund.PublicId}");
    }

    private async Task<decimal> AlreadyRefundedAsync(long paymentId, CancellationToken ct) =>
        await db.Set<Refund>().AsNoTracking().Where(r => r.PaymentId == paymentId && Counted.Contains(r.Status))
            .SumAsync(r => r.Amount, ct).ConfigureAwait(false);

    private async Task<Refund> FindAsync(Guid refundId, CancellationToken ct) =>
        await db.Set<Refund>().AsNoTracking().FirstOrDefaultAsync(r => r.PublicId == refundId, ct).ConfigureAwait(false)
        ?? throw AppException.NotFound();

    private async Task<Refund> TrackedAsync(long id, string? ifMatch, CancellationToken ct)
    {
        var refund = await db.Set<Refund>().FirstAsync(r => r.Id == id, ct).ConfigureAwait(false);
        await db.Entry(refund).ReloadAsync(ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, Concurrency.ETag(refund.RowVersion));
        return refund;
    }

    private static void RequireNoDispute(Booking booking)
    {
        if (booking.HasOpenDispute)
        {
            throw PaymentErrors.Dispute();
        }
    }

    private static AppException StateError(Refund refund, string message) =>
        new AppException(ErrorKind.Conflict, BookingErrors.InvalidStateTransition, message)
            .WithDetail("currentStatus", refund.Status.ToString());

    private static RefundResult Result(Refund refund, string? providerStatus, RefundRecovery? recovery) =>
        new(refund.PublicId, refund.Status.ToString(), refund.FaultParty.ToString(), providerStatus, recovery)
        {
            Etag = Concurrency.ETag(refund.RowVersion),
        };

    /// <summary>Still to take back from the provider: their ProviderPayable debits for this refund (L-6a).</summary>
    private static decimal RecoveryAmount(Refund refund, IReadOnlyList<LedgerLine> lines) =>
        refund.FaultParty != FaultParty.Provider ? 0
        : lines.Where(l => l.AccountType == nameof(ProviderPayable)).Sum(l => l.Debit - l.Credit);

    internal async Task<IReadOnlyList<RefundListItem>> ItemsAsync(IReadOnlyList<Refund> refunds, CancellationToken ct)
    {
        var bookingIds = refunds.Select(r => r.BookingId).Distinct().ToList();
        var paymentIds = refunds.Select(r => r.PaymentId).Distinct().ToList();
        var bookings = await db.Set<Booking>().AsNoTracking().Where(b => bookingIds.Contains(b.Id))
            .ToDictionaryAsync(b => b.Id, ct).ConfigureAwait(false);
        var items = await db.Set<Payment>().AsNoTracking().Where(p => paymentIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, ct).ConfigureAwait(false);
        return refunds.Select(r =>
        {
            var booking = bookings[r.BookingId];
            var (_, back) = Split(items[r.PaymentId], booking, r.Amount);
            return new RefundListItem(r.PublicId, booking.BookingNumber, r.Amount, r.FaultParty.ToString(), back,
                r.Method.ToString(), r.ManualTransferRef, r.Status.ToString(), r.RecoverFromProvider,
                r.RecoverFromProvider && r.Status == RefundStatus.Processed ? "PendingRecovery" : null,
                DateTime.SpecifyKind(r.CreatedAt, DateTimeKind.Utc));
        }).ToList();
    }

    private async Task InTransactionAsync(long bookingId, Func<Booking, DateTime, Task> change, CancellationToken ct)
    {
        var providerId = await db.Set<Booking>().AsNoTracking().Where(b => b.Id == bookingId).Select(b => b.ProviderId)
            .FirstAsync(ct).ConfigureAwait(false);
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async token =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(token).ConfigureAwait(false);
            await calendar.LockProviderAsync(providerId, token).ConfigureAwait(false);
            var booking = await db.Set<Booking>().FirstAsync(b => b.Id == bookingId, token).ConfigureAwait(false);
            await db.Entry(booking).ReloadAsync(token).ConfigureAwait(false);
            await change(booking, clock.UtcNow.UtcDateTime).ConfigureAwait(false);
            await db.SaveChangesOrFailIfChangedAsync(token).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(token).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
    }
}
