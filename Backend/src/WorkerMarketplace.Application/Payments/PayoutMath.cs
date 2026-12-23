using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Discovery;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Payments;
using WorkerMarketplace.Core.Providers;
using static WorkerMarketplace.Core.Payments.LedgerAccountType;

namespace WorkerMarketplace.Application.Payments;

/// <summary>
/// What a provider can be paid (D-110), worked out from the ledger: for each booking, what ProviderPayable still owes
/// it (its due lines minus cash kept and earlier payouts, refunds left out), counted only once the customer has paid
/// online; cash commission owed; refund recovery still to take back. Disputed bookings wait (FR-DSP-003).
/// </summary>
public sealed class PayoutMath(IAppDbContext db, ILedgerAccounts accounts)
{
    private static readonly PaymentStatus[] PaidOnline =
        [PaymentStatus.Paid, PaymentStatus.PartiallyRefunded, PaymentStatus.Refunded];

    private static readonly TimeSpan NepalOffset = SlotGrid.ToNepal(DateTime.UnixEpoch) - DateTime.UnixEpoch;

    public sealed record BookingDue(long BookingId, decimal Net, bool Disputed);

    public sealed record Position(
        long ProviderId,
        IReadOnlyList<BookingDue> Bookings,
        decimal CashCommissionOwed,
        decimal RecoveryPending)
    {
        public decimal Payable => Bookings.Where(b => !b.Disputed).Sum(b => b.Net);

        public decimal HeldForDispute => Bookings.Where(b => b.Disputed).Sum(b => b.Net);

        public decimal CashDeduction => Math.Min(Math.Max(0, CashCommissionOwed), Payable);

        public decimal RecoveryDeduction => Math.Min(Math.Max(0, RecoveryPending), Payable - CashDeduction);

        public decimal Amount => Payable - CashDeduction - RecoveryDeduction;
    }

    /// <summary>Providers with any payable or commission account.</summary>
    public Task<List<long>> ProvidersWithMoneyAsync(CancellationToken ct) =>
        db.Set<LedgerAccount>().AsNoTracking()
            .Where(a => a.ProviderId != null && (a.AccountType == ProviderPayable || a.AccountType == ProviderCashCommissionDue))
            .Select(a => a.ProviderId!.Value).Distinct().ToListAsync(ct);

    /// <summary>The provider's position for online payments made before the end of <paramref name="until"/> (Nepal date).</summary>
    public async Task<Position> PositionAsync(long providerId, DateOnly? until, CancellationToken ct)
    {
        var payable = await accounts.IdOfAsync(ProviderPayable, providerId, ct).ConfigureAwait(false);
        var commissionDue = await accounts.IdOfAsync(ProviderCashCommissionDue, providerId, ct).ConfigureAwait(false);
        DateTime? cutoff = until is { } day ? day.AddDays(1).ToDateTime(TimeOnly.MinValue) - NepalOffset : null;

        var unpaid = await db.Set<LedgerEntry>().AsNoTracking()
            .Where(e => e.AccountId == payable && e.BookingId != null && e.RefundId == null)
            .GroupBy(e => e.BookingId!.Value)
            .Select(g => new { BookingId = g.Key, Net = g.Sum(e => e.Credit - e.Debit) })
            .Where(x => x.Net > 0).ToListAsync(ct).ConfigureAwait(false);
        var ids = unpaid.Select(u => u.BookingId).ToList();
        var items = await db.Set<Payment>().AsNoTracking().Where(p => ids.Contains(p.BookingId))
            .Select(p => new { p.BookingId, p.Method, p.Status, p.PaidAt }).ToListAsync(ct).ConfigureAwait(false);
        var disputed = await db.Set<Booking>().AsNoTracking().Where(b => ids.Contains(b.Id) && b.HasOpenDispute)
            .Select(b => b.Id).ToListAsync(ct).ConfigureAwait(false);

        var bookings = unpaid.Where(u =>
            {
                var mine = items.Where(i => i.BookingId == u.BookingId).ToList();
                return mine.Any(i => i.Method == PaymentMethod.Online && PaidOnline.Contains(i.Status)
                                     && (cutoff == null || i.PaidAt < cutoff))
                       && !mine.Any(i => i.Status is PaymentStatus.Pending or PaymentStatus.CashMismatch);
            })
            .Select(u => new BookingDue(u.BookingId, u.Net, disputed.Contains(u.BookingId)))
            .OrderBy(b => b.BookingId).ToList();

        var owed = await db.Set<LedgerEntry>().AsNoTracking().Where(e => e.AccountId == commissionDue)
            .SumAsync(e => e.Debit - e.Credit, ct).ConfigureAwait(false);
        var refundDebits = await db.Set<LedgerEntry>().AsNoTracking()
            .Where(e => e.AccountId == payable && e.RefundId != null).SumAsync(e => e.Debit - e.Credit, ct)
            .ConfigureAwait(false);
        var recovered = await db.Set<Payout>().AsNoTracking()
            .Where(p => p.ProviderId == providerId && p.Status == PayoutStatus.Paid)
            .SumAsync(p => p.RefundRecoveryDeducted, ct).ConfigureAwait(false);
        return new Position(providerId, bookings, owed, refundDebits - recovered);
    }

    /// <summary>The account a line would pay to, and why it is held (null: payable).</summary>
    public async Task<(long? AccountId, string? HoldReason)> AccountFor(long providerId, CancellationToken ct)
    {
        var current = await db.Set<PayoutAccount>().AsNoTracking()
            .Where(a => a.ProviderId == providerId
                        && (a.Status == PayoutAccountStatus.Active || a.Status == PayoutAccountStatus.PendingReview))
            .Select(a => new { a.Id, a.Status }).ToListAsync(ct).ConfigureAwait(false);
        var pending = current.FirstOrDefault(a => a.Status == PayoutAccountStatus.PendingReview);
        var active = current.FirstOrDefault(a => a.Status == PayoutAccountStatus.Active);
        return pending is not null ? (pending.Id, "AccountUnderReview")
            : active is not null ? (active.Id, null)
            : (null, "NoPayoutAccount");
    }
}
