using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Application.Payments.Contracts;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Payments;
using static WorkerMarketplace.Core.Payments.LedgerAccountType;

namespace WorkerMarketplace.Application.Payments;

/// <summary>
/// Staff views of payments (list, search, detail with transactions, ledger and refunds) and resolving a cash
/// mismatch or a payment exception (step 9.5, D-109; API_PAYMENTS_ADMIN_SUPPORT §11). Admins never record a payment:
/// they accept the cash amount both sides agree on (FR-PAY-019, FR-PAY-023), and corrections are reversals.
/// </summary>
public sealed class AdminPaymentService(
    IAppDbContext db,
    Ledger ledger,
    CashPayments cash,
    RefundService refunds,
    IBookingCalendar calendar,
    AuditTrail audit,
    ICurrentUser currentUser,
    IClock clock)
{
    public const string ResolutionNotAllowed = "RESOLUTION_NOT_ALLOWED";
    public const string MatchedNoChange = "MatchedNoChange";
    public const string AcceptCashAmount = "AcceptCashAmount";
    public const string CorrectWithReversal = "CorrectWithReversal";

    public async Task<AdminPaymentList> ListAsync(IReadOnlyList<PaymentStatus> statuses, PaymentMethod? method,
        PaymentPurpose? purpose, string? text, int page, int pageSize, CancellationToken ct)
    {
        var query = db.Set<Payment>().AsNoTracking()
            .Where(p => (statuses.Count == 0 || statuses.Contains(p.Status))
                        && (method == null || p.Method == method) && (purpose == null || p.Purpose == purpose));
        if (!string.IsNullOrWhiteSpace(text))
        {
            // Booking number, receipt number, the payment company's reference, or the customer's name or phone.
            var q = text.Trim();
            query = query.Where(p =>
                db.Set<Booking>().Any(b => b.Id == p.BookingId && (b.BookingNumber.Contains(q)
                    || db.Set<User>().Any(u => u.Id == b.CustomerUserId && (u.FullName!.Contains(q) || (u.PhoneNumber != null && u.PhoneNumber.Contains(q))))))
                || (p.ReceiptNumber != null && p.ReceiptNumber.Contains(q))
                || db.Set<PaymentTransaction>().Any(t => t.PaymentId == p.Id && t.GatewayReference != null
                                                         && t.GatewayReference.Contains(q)));
        }

        var total = await query.CountAsync(ct).ConfigureAwait(false);
        var payments = await query.OrderByDescending(p => p.Id).Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(ct).ConfigureAwait(false);
        return new AdminPaymentList(await ItemsAsync(payments, ct).ConfigureAwait(false), page, pageSize, total);
    }

    public async Task<AdminPaymentDetail> DetailAsync(Guid paymentId, CancellationToken ct)
    {
        var payment = await db.Set<Payment>().AsNoTracking().FirstOrDefaultAsync(p => p.PublicId == paymentId, ct)
                          .ConfigureAwait(false)
                      ?? throw AppException.NotFound();
        var bookingPublicId = await db.Set<Booking>().AsNoTracking().Where(b => b.Id == payment.BookingId)
            .Select(b => b.PublicId).FirstAsync(ct).ConfigureAwait(false);
        var transactions = await db.Set<PaymentTransaction>().AsNoTracking().Where(t => t.PaymentId == payment.Id)
            .OrderBy(t => t.Id)
            .Select(t => new TransactionLine(t.Kind.ToString(), t.GatewayReference, t.Status, t.Amount,
                DateTime.SpecifyKind(t.ReceivedAt, DateTimeKind.Utc)))
            .ToListAsync(ct).ConfigureAwait(false);
        var lines = await LedgerLinesAsync(db, e => e.PaymentId == payment.Id, ct).ConfigureAwait(false);
        var paymentRefunds = await db.Set<Refund>().AsNoTracking().Where(r => r.PaymentId == payment.Id)
            .OrderBy(r => r.Id).ToListAsync(ct).ConfigureAwait(false);
        return new AdminPaymentDetail((await ItemsAsync([payment], ct).ConfigureAwait(false))[0], bookingPublicId,
            payment.CashRecordedAmount, payment.CustomerConfirmedAmount,
            payment.PaidAt is { } paid ? DateTime.SpecifyKind(paid, DateTimeKind.Utc) : null,
            transactions, lines, await refunds.ItemsAsync(paymentRefunds, ct).ConfigureAwait(false));
    }

    /// <summary>
    /// <c>MatchedNoChange</c> closes it with no ledger change. <c>AcceptCashAmount</c> (cash mismatches only) marks the
    /// item Paid at the accepted amount: if that differs from what was due, the item's L-1 is reversed and posted again
    /// on the accepted amount (commission on it), then L-3. <c>CorrectWithReversal</c> (online exceptions with a payment,
    /// step 9.7) reverses one journal of that payment (L-11) and posts it again scaled to the correct amount; the
    /// original entries are never changed. If-Match is the exception's version from the list.
    /// </summary>
    public async Task<ExceptionResolved> ResolveAsync(Guid exceptionId, string? ifMatch, ResolveExceptionInput input,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var found = await db.Set<ReconciliationException>().AsNoTracking()
                        .FirstOrDefaultAsync(e => e.PublicId == exceptionId, ct).ConfigureAwait(false)
                    ?? throw AppException.NotFound();
        var correct = input.Resolution == CorrectWithReversal;
        if (correct && (found.PaymentId is null || found.ExceptionType == ReconciliationExceptionType.CashMismatch))
        {
            throw new AppException(ErrorKind.BusinessRule, ResolutionNotAllowed, found.PaymentId is null
                ? "There is no payment on the platform to correct; close it with a note instead."
                : "A cash mismatch is settled by accepting a cash amount.");
        }

        var accept = input.Resolution == AcceptCashAmount;
        if (accept && found.ExceptionType != ReconciliationExceptionType.CashMismatch)
        {
            throw new AppException(ErrorKind.BusinessRule, ResolutionNotAllowed,
                "Only a cash mismatch can be settled by accepting a cash amount.");
        }

        var item = found.PaymentId is { } id
            ? await db.Set<Payment>().AsNoTracking().FirstAsync(p => p.Id == id, ct).ConfigureAwait(false)
            : null;
        var providerId = item is null
            ? (long?)null
            : await db.Set<Booking>().AsNoTracking().Where(b => b.Id == item.BookingId).Select(b => b.ProviderId)
                .FirstAsync(ct).ConfigureAwait(false);
        var lastEntry = await db.Set<LedgerEntry>().AsNoTracking().MaxAsync(e => (long?)e.Id, ct).ConfigureAwait(false) ?? 0;
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async token =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(token).ConfigureAwait(false);
            if (providerId is { } p)
            {
                await calendar.LockProviderAsync(p, token).ConfigureAwait(false);
            }

            var exception = await db.Set<ReconciliationException>().FirstAsync(e => e.Id == found.Id, token)
                .ConfigureAwait(false);
            await db.Entry(exception).ReloadAsync(token).ConfigureAwait(false);
            if (exception.Status != ReconciliationStatus.Open)
            {
                throw new AppException(ErrorKind.Conflict, ErrorCodes.AlreadyInState, "This was already dealt with.");
            }

            Concurrency.Require(ifMatch, ReconciliationService.ETag(exception));
            if (accept)
            {
                await AcceptAsync(item!.Id, input.AcceptedCashAmount!.Value, token).ConfigureAwait(false);
            }

            if (correct)
            {
                await CorrectAsync(item!, input.Reversal!.JournalId!.Value, input.Reversal.CorrectAmount!.Value, token)
                    .ConfigureAwait(false);
            }

            exception.Status = ReconciliationStatus.Resolved;
            exception.ResolvedByUserId = currentUser.RequireUserId();
            exception.ResolutionNote = input.Reason?.Text?.Trim();
            audit.Add("reconciliation.resolve", nameof(ReconciliationException), exception.PublicId.ToString(),
                currentUser.UserId, currentUser.Role ?? "Staff",
                after: new { input.Resolution, input.AcceptedCashAmount, input.Reversal }, note: exception.ResolutionNote);
            await db.SaveChangesOrFailIfChangedAsync(token).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(token).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);

        var journals = item is null || !(accept || correct)
            ? []
            : await db.Set<LedgerEntry>().AsNoTracking()
                .Where(e => e.PaymentId == item.Id && e.Id > lastEntry)
                .OrderBy(e => e.Id).Select(e => e.JournalId).Distinct().ToListAsync(ct).ConfigureAwait(false);
        return new ExceptionResolved(found.PublicId, nameof(ReconciliationStatus.Resolved),
            accept ? input.AcceptedCashAmount : null, journals);
    }

    /// <summary>
    /// L-11 reverses the chosen journal of this payment, then the same lines are posted again scaled to the correct
    /// total (each side rounded to 2 decimals; any rounding cent goes on that side's largest line).
    /// </summary>
    private async Task CorrectAsync(Payment item, Guid journalId, decimal correctAmount, CancellationToken ct)
    {
        var entries = await (from e in db.Set<LedgerEntry>().AsNoTracking()
                             join a in db.Set<LedgerAccount>().AsNoTracking() on e.AccountId equals a.Id
                             where e.JournalId == journalId
                             orderby e.Id
                             select new { Entry = e, a.AccountType, a.ProviderId }).ToListAsync(ct).ConfigureAwait(false);
        var ids = entries.Select(e => e.Entry.Id).ToList();
        if (entries.Count == 0 || entries.Any(e => e.Entry.PaymentId != item.Id || e.Entry.ReversesEntryId != null)
            || await db.Set<LedgerEntry>().AnyAsync(e => e.ReversesEntryId != null && ids.Contains(e.ReversesEntryId.Value), ct)
                .ConfigureAwait(false))
        {
            throw new AppException(ErrorKind.BusinessRule, ResolutionNotAllowed,
                "Choose a journal of this payment that has not been reversed and is not itself a reversal.");
        }

        var total = entries.Sum(e => e.Entry.Debit);
        if (correctAmount == total)
        {
            throw FieldErrors.Invalid("reversal.correctAmount", "NO_CHANGE", "The journal already has this amount.");
        }

        var first = entries[0].Entry;
        await ledger.ReverseAsync(journalId, $"L-11 correction: {first.Description}", ct).ConfigureAwait(false);
        var scaled = entries.Select(e => new
        {
            e.AccountType, e.ProviderId,
            Debit = Math.Round(e.Entry.Debit * correctAmount / total, 2, MidpointRounding.AwayFromZero),
            Credit = Math.Round(e.Entry.Credit * correctAmount / total, 2, MidpointRounding.AwayFromZero),
        }).ToList();
        var debitFix = correctAmount - scaled.Sum(l => l.Debit);
        var creditFix = correctAmount - scaled.Sum(l => l.Credit);
        var largestDebit = scaled.IndexOf(scaled.MaxBy(l => l.Debit)!);
        var largestCredit = scaled.IndexOf(scaled.MaxBy(l => l.Credit)!);
        var journal = new LedgerJournal($"{first.Description} (corrected to {correctAmount:0.00})")
        {
            BookingId = first.BookingId, PaymentId = first.PaymentId, RefundId = first.RefundId,
            PayoutId = first.PayoutId, SettlementId = first.SettlementId,
        };
        for (var i = 0; i < scaled.Count; i++)
        {
            var line = scaled[i];
            var debit = line.Debit + (i == largestDebit ? debitFix : 0);
            var credit = line.Credit + (i == largestCredit ? creditFix : 0);
            if (debit != 0)
            {
                journal.Debit(line.AccountType, debit, line.ProviderId);
            }

            if (credit != 0)
            {
                journal.Credit(line.AccountType, credit, line.ProviderId);
            }
        }

        await ledger.PostAsync(journal, ct).ConfigureAwait(false);
    }

    private async Task AcceptAsync(long paymentId, decimal accepted, CancellationToken ct)
    {
        var item = await db.Set<Payment>().FirstAsync(p => p.Id == paymentId, ct).ConfigureAwait(false);
        await db.Entry(item).ReloadAsync(ct).ConfigureAwait(false);
        if (item.Status != PaymentStatus.CashMismatch)
        {
            throw new AppException(ErrorKind.Conflict, ErrorCodes.AlreadyInState, "This amount is no longer in question.");
        }

        var booking = await db.Set<Booking>().FirstAsync(b => b.Id == item.BookingId, ct).ConfigureAwait(false);
        var now = clock.UtcNow.UtcDateTime;
        if (accepted != item.Amount)
        {
            // Re-base what was due on the accepted amount: reverse the item's due journal and post it again.
            var due = await db.Set<LedgerEntry>().AsNoTracking()
                .Where(e => e.PaymentId == item.Id && e.ReversesEntryId == null && e.Description.StartsWith("L-1"))
                .OrderByDescending(e => e.Id).Select(e => e.JournalId).FirstAsync(ct).ConfigureAwait(false);
            await ledger.ReverseAsync(due, $"L-11 cash amount accepted on {booking.BookingNumber}", ct)
                .ConfigureAwait(false);
            var withCommission = BookingCharges.HasCommission(item.Purpose);
            var oldCommission = withCommission ? BookingCharges.CommissionOn(item.Amount, booking.CommissionPercent) : 0;
            var newCommission = withCommission ? BookingCharges.CommissionOn(accepted, booking.CommissionPercent) : 0;
            var journal = new LedgerJournal(withCommission
                ? $"L-1 {item.Purpose} due on {booking.BookingNumber} (accepted cash amount)"
                : $"L-1v cancellation fee due on {booking.BookingNumber} (accepted cash amount)")
            {
                BookingId = booking.Id, PaymentId = item.Id,
            }.Debit(CustomerReceivable, accepted).Credit(ProviderPayable, accepted - newCommission, booking.ProviderId);
            if (newCommission > 0)
            {
                journal.Credit(PlatformCommission, newCommission);
            }

            await ledger.PostAsync(journal, ct).ConfigureAwait(false);
            if (withCommission
                && await db.Set<Commission>().FirstOrDefaultAsync(c => c.BookingId == booking.Id, ct).ConfigureAwait(false)
                    is { } commission)
            {
                commission.GrossAmount += accepted - item.Amount;
                commission.CommissionAmount += newCommission - oldCommission;
                commission.NetAmount = commission.GrossAmount - commission.CommissionAmount;
            }

            item.Amount = accepted;
        }

        await cash.MarkPaidAsync(booking, item, now, ct).ConfigureAwait(false);
    }

    internal static async Task<IReadOnlyList<LedgerLine>> LedgerLinesAsync(IAppDbContext db,
        Expression<Func<LedgerEntry, bool>> filter, CancellationToken ct) =>
        await (from entry in db.Set<LedgerEntry>().AsNoTracking().Where(filter)
               join account in db.Set<LedgerAccount>().AsNoTracking() on entry.AccountId equals account.Id
               orderby entry.Id
               select new LedgerLine(entry.PublicId, entry.JournalId, account.AccountType.ToString(), account.ProviderId,
                   entry.Debit, entry.Credit, entry.Description, entry.ReversesEntryId != null,
                   DateTime.SpecifyKind(entry.PostedAt, DateTimeKind.Utc)))
            .ToListAsync(ct).ConfigureAwait(false);

    private async Task<IReadOnlyList<AdminPaymentListItem>> ItemsAsync(IReadOnlyList<Payment> payments,
        CancellationToken ct)
    {
        var bookingIds = payments.Select(p => p.BookingId).Distinct().ToList();
        var paymentIds = payments.Select(p => p.Id).ToList();
        var numbers = await db.Set<Booking>().AsNoTracking().Where(b => bookingIds.Contains(b.Id))
            .ToDictionaryAsync(b => b.Id, b => b.BookingNumber, ct).ConfigureAwait(false);
        var attempts = await db.Set<PaymentTransaction>().AsNoTracking()
            .Where(t => paymentIds.Contains(t.PaymentId) && t.Kind == PaymentTransactionKind.Initiate)
            .GroupBy(t => t.PaymentId).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct).ConfigureAwait(false);
        return payments.Select(p => new AdminPaymentListItem(p.PublicId, numbers[p.BookingId], p.Purpose.ToString(),
            p.Method.ToString(), p.Gateway?.ToString(), p.Amount, p.Status.ToString(), attempts.GetValueOrDefault(p.Id),
            p.VerifiedAt is { } verified ? DateTime.SpecifyKind(verified, DateTimeKind.Utc) : null, p.ReceiptNumber))
            .ToList();
    }
}
