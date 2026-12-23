using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Bookings.Contracts;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Discovery;
using WorkerMarketplace.Application.Payments.Contracts;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Payments;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Application.Payments;

/// <summary>
/// What individual workers and company admins see about their money (step 9.4, D-108): earnings per booking, the
/// summary with cash commission owed and the next payout, payouts and their bookings, company earnings and reports.
/// Figures come from <c>pay.Commissions</c>, the payment items and the ledger, so they match the admin views.
/// </summary>
public sealed class ProviderMoneyService(
    IAppDbContext db,
    CurrentProviderLookup providers,
    BookingLookups lookups,
    Ledger ledger,
    ILedgerAccounts accounts,
    IClock clock)
{
    private const int MaxDays = 366;
    private const int DefaultDays = 30;

    // ---------- payout status words (API) ----------
    private const string Pending = "Pending";
    private const string IncludedInPayout = "IncludedInPayout";
    private const string OnHoldDispute = "OnHoldDispute";
    private const string OnHoldAccountReview = "OnHoldAccountReview";
    private const string CommissionOwed = "CommissionOwed";
    private const string Settled = "Settled";

    private static readonly TimeSpan NepalOffset = SlotGrid.ToNepal(DateTime.UnixEpoch) - DateTime.UnixEpoch;

    public async Task<EarningsPage> EarningsAsync(DateOnly? from, DateOnly? to, int page, int pageSize, string language,
        CancellationToken ct)
    {
        var provider = await providers.FindMyProviderAsync(ct).ConfigureAwait(false);
        var (start, end) = Range(from, to);
        var rows = await RowsAsync(provider.Id, start, end, language, withMembers: false, ct).ConfigureAwait(false);
        var deductions = await DeductionsAsync(provider.Id, start, end, ct).ConfigureAwait(false);
        return Paged(rows, deductions, page, pageSize);
    }

    /// <summary>Staff: the same rows a provider sees on their earnings page (AD-19 statement).</summary>
    public async Task<EarningsPage> StatementAsync(Guid providerPublicId, DateOnly? from, DateOnly? to, int page,
        int pageSize, string language, CancellationToken ct)
    {
        var providerId = await db.Set<Provider>().AsNoTracking().Where(p => p.PublicId == providerPublicId)
                             .Select(p => (long?)p.Id).FirstOrDefaultAsync(ct).ConfigureAwait(false)
                         ?? throw AppException.NotFound();
        var (start, end) = Range(from, to);
        var rows = await RowsAsync(providerId, start, end, language, withMembers: false, ct).ConfigureAwait(false);
        var deductions = await DeductionsAsync(providerId, start, end, ct).ConfigureAwait(false);
        return Paged(rows, deductions, page, pageSize);
    }

    public async Task<EarningsSummary> SummaryAsync(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var provider = await providers.FindMyProviderAsync(ct).ConfigureAwait(false);
        var (start, end) = Range(from, to);
        return await SummaryForAsync(provider.Id, start, end, ct).ConfigureAwait(false);
    }

    public async Task<EarningsPage> CompanyEarningsAsync(DateOnly? from, DateOnly? to, Guid? memberId, int page,
        int pageSize, string language, CancellationToken ct)
    {
        var company = await providers.FindMyProviderAsync(ct).ConfigureAwait(false);
        var (start, end) = Range(from, to);
        var rows = await RowsAsync(company.Id, start, end, language, withMembers: true, ct).ConfigureAwait(false);
        if (memberId is { } member)
        {
            rows = rows.Where(r => r.Member?.PublicId == member).ToList();
        }

        var deductions = await DeductionsAsync(company.Id, start, end, ct).ConfigureAwait(false);
        var summary = await SummaryForAsync(company.Id, start, end, ct, rows).ConfigureAwait(false);
        return Paged(rows, deductions, page, pageSize) with { Summary = summary };
    }

    public async Task<PayoutList> PayoutsAsync(int page, int pageSize, CancellationToken ct)
    {
        var provider = await providers.FindMyProviderAsync(ct).ConfigureAwait(false);
        var query = from payout in db.Set<Payout>().AsNoTracking()
                    join run in db.Set<PayoutRun>().AsNoTracking() on payout.PayoutRunId equals run.Id
                    where payout.ProviderId == provider.Id
                    select new { payout, run.PeriodStart, run.PeriodEnd };
        var total = await query.CountAsync(ct).ConfigureAwait(false);
        var rows = await query.OrderByDescending(x => x.PeriodStart).ThenByDescending(x => x.payout.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct).ConfigureAwait(false);

        var accountIds = rows.Select(r => r.payout.PayoutAccountId).OfType<long>().Distinct().ToList();
        var payoutAccounts = await db.Set<PayoutAccount>().AsNoTracking().Where(a => accountIds.Contains(a.Id))
            .ToDictionaryAsync(a => a.Id, ct).ConfigureAwait(false);
        var items = rows.Select(r =>
        {
            var account = r.payout.PayoutAccountId is { } id ? payoutAccounts.GetValueOrDefault(id) : null;
            return new PayoutListItem(r.payout.PublicId, r.PeriodStart, r.PeriodEnd, r.payout.GrossPayable,
                r.payout.CashCommissionDeducted, r.payout.RefundRecoveryDeducted, r.payout.Amount,
                r.payout.Status.ToString(), HoldReasonOf(r.payout, account), r.payout.TransferRef,
                r.payout.PaidAt is { } paid ? DateTime.SpecifyKind(paid, DateTimeKind.Utc) : null,
                account?.AccountNumberLast4);
        }).ToList();
        return new PayoutList(items, page, pageSize, total);
    }

    public async Task<PayoutDetail> PayoutAsync(Guid payoutId, CancellationToken ct)
    {
        var provider = await providers.FindMyProviderAsync(ct).ConfigureAwait(false);
        var payout = await db.Set<Payout>().AsNoTracking()
                         .FirstOrDefaultAsync(p => p.PublicId == payoutId && p.ProviderId == provider.Id, ct)
                         .ConfigureAwait(false)
                     ?? throw AppException.NotFound();

        // Each booking paid out carries the payout on its ProviderPayable line (L-9, step 9.6).
        var payable = await accounts.IdOfAsync(LedgerAccountType.ProviderPayable, provider.Id, ct).ConfigureAwait(false);
        var lines = await (from entry in db.Set<LedgerEntry>().AsNoTracking()
                           join booking in db.Set<Booking>().AsNoTracking() on entry.BookingId equals booking.Id
                           where entry.PayoutId == payout.Id && entry.AccountId == payable
                           group entry by booking.BookingNumber into g
                           select new PayoutLine(g.Key, g.Sum(e => e.Debit - e.Credit)))
            .ToListAsync(ct).ConfigureAwait(false);

        var deductions = new List<PayoutDeduction>();
        if (payout.CashCommissionDeducted > 0)
        {
            deductions.Add(new PayoutDeduction("CashCommission", null, payout.CashCommissionDeducted));
        }

        if (payout.RefundRecoveryDeducted > 0)
        {
            deductions.Add(new PayoutDeduction("RefundRecovery", null, payout.RefundRecoveryDeducted));
        }

        return new PayoutDetail(payout.PublicId, payout.Status.ToString(), payout.Amount,
            lines.OrderBy(l => l.BookingNumber, StringComparer.Ordinal).ToList(), deductions);
    }

    public async Task<CompanyReport> CompanyReportAsync(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var company = await providers.FindMyProviderAsync(ct).ConfigureAwait(false);
        var (start, end) = Range(from, to);
        var (fromUtc, toUtc) = Utc(start, end);

        var completedIds = await db.Set<Booking>().AsNoTracking()
            .Where(b => b.ProviderId == company.Id && b.CompletedAt >= fromUtc && b.CompletedAt < toUtc)
            .Select(b => b.Id).ToListAsync(ct).ConfigureAwait(false);
        var members = await lookups.MembersAsync(completedIds, ct).ConfigureAwait(false);
        var byMember = members.Values.GroupBy(m => m.UserId)
            .Select(g => new MemberJobs(g.First().Ref.FirstName, g.Count()))
            .OrderByDescending(m => m.Completed).ThenBy(m => m.Member, StringComparer.Ordinal).ToList();

        var cancellations = await db.Set<Booking>().AsNoTracking().CountAsync(b =>
            b.ProviderId == company.Id && b.CancelledAt >= fromUtc && b.CancelledAt < toUtc
            && b.CancelledByRole == ActorRoles.Provider, ct).ConfigureAwait(false);

        var ratings = await db.Set<Review>().AsNoTracking()
            .Where(r => r.ProviderId == company.Id && r.HiddenAt == null && r.CreatedAt >= fromUtc && r.CreatedAt < toUtc)
            .Select(r => (int)r.Rating).ToListAsync(ct).ConfigureAwait(false);

        var accepted = await db.Set<Booking>().AsNoTracking()
            .Where(b => b.ProviderId == company.Id && b.CreatedAt >= fromUtc && b.CreatedAt < toUtc
                        && b.AcceptedAt != null)
            .Select(b => new { b.CreatedAt, AcceptedAt = b.AcceptedAt!.Value }).ToListAsync(ct).ConfigureAwait(false);

        var firstAssignments = await (from assignment in db.Set<BookingAssignment>().AsNoTracking()
                                      join booking in db.Set<Booking>().AsNoTracking()
                                          on assignment.BookingId equals booking.Id
                                      where booking.ProviderId == company.Id && assignment.AssignedAt >= fromUtc
                                            && assignment.AssignedAt < toUtc
                                      group new { assignment.AssignedAt, booking.SlotStart } by booking.Id into g
                                      select g.OrderBy(x => x.AssignedAt).First())
            .ToListAsync(ct).ConfigureAwait(false);

        return new CompanyReport(start, end, byMember, cancellations,
            ratings.Count == 0 ? null : Math.Round((decimal)ratings.Average(), 1, MidpointRounding.AwayFromZero),
            ratings.Count,
            Median(accepted.Select(a => (a.AcceptedAt - a.CreatedAt).TotalMinutes)),
            Median(firstAssignments.Select(a => (a.SlotStart - a.AssignedAt).TotalHours)));
    }

    // ---------- shared ----------

    /// <summary>Nepal dates, both ends included; default the last 30 days; at most a year.</summary>
    internal (DateOnly From, DateOnly To) Range(DateOnly? from, DateOnly? to)
    {
        var today = SlotGrid.NepalDateOf(clock.UtcNow.UtcDateTime);
        var end = to ?? today;
        var start = from ?? end.AddDays(-(DefaultDays - 1));
        if (start > end || end.DayNumber - start.DayNumber + 1 > MaxDays)
        {
            throw new AppException(ErrorKind.BusinessRule, ProviderErrors.DateRangeInvalid,
                "Choose a start date before the end date, at most one year apart.");
        }

        return (start, end);
    }

    private static (DateTime FromUtc, DateTime ToUtc) Utc(DateOnly from, DateOnly to) =>
        (from.ToDateTime(TimeOnly.MinValue) - NepalOffset, to.AddDays(1).ToDateTime(TimeOnly.MinValue) - NepalOffset);

    private static EarningsPage Paged(List<EarningRow> rows, IReadOnlyList<EarningDeduction> deductions, int page,
        int pageSize) =>
        new(rows.Skip((page - 1) * pageSize).Take(pageSize).ToList(), deductions, page, pageSize, rows.Count);

    private async Task<EarningsSummary> SummaryForAsync(long providerId, DateOnly start, DateOnly end,
        CancellationToken ct, List<EarningRow>? rangeRows = null)
    {
        rangeRows ??= await RowsAsync(providerId, start, end, "en", withMembers: false, ct).ConfigureAwait(false);
        var owed = await ledger.BalanceAsync(LedgerAccountType.ProviderCashCommissionDue, providerId, ct)
            .ConfigureAwait(false);

        // Everything not yet paid out, whatever its date: what the next payout would carry.
        var open = await RowsAsync(providerId, null, null, "en", withMembers: false, ct).ConfigureAwait(false);
        var cashJobs = open.Where(r => r.PayoutStatus == CommissionOwed)
            .Select(r => new CashCommissionJob(r.BookingNumber, r.Commission)).ToList();
        var settlements = await db.Set<CashCommissionSettlement>().AsNoTracking()
            .Where(s => s.ProviderId == providerId).OrderByDescending(s => s.RecordedAt).Take(20)
            .Select(s => new { s.RecordedAt, s.Amount, s.Method, s.Reference }).ToListAsync(ct).ConfigureAwait(false);

        var accountStatus = await AccountStatusAsync(providerId, ct).ConfigureAwait(false);
        var online = open.Where(r => r.Method == nameof(PaymentMethod.Online) && r.PaymentStatus == nameof(PaymentStatus.Paid))
            .ToList();
        var eligible = online.Where(r => r.PayoutStatus == Pending).Sum(r => r.Net);
        var held = online.Where(r => r.PayoutStatus is OnHoldDispute or OnHoldAccountReview).Sum(r => r.Net);

        var today = SlotGrid.NepalDateOf(clock.UtcNow.UtcDateTime);
        var periodStart = today.AddDays(-(((int)today.DayOfWeek - (int)DayOfWeek.Friday + 7) % 7));
        var next = new NextPayout(periodStart.AddDays(7), periodStart, periodStart.AddDays(6),
            Math.Max(0, eligible - Math.Max(0, owed)), held, accountStatus);

        return new EarningsSummary(start, end, rangeRows.Sum(r => r.Gross), rangeRows.Sum(r => r.Commission),
            rangeRows.Sum(r => r.Net), owed, cashJobs,
            settlements.Select(s => new SettlementLine(DateTime.SpecifyKind(s.RecordedAt, DateTimeKind.Utc), s.Amount,
                s.Method.ToString(), s.Reference)).ToList(), next);
    }

    /// <summary>Active, PendingReview (a new or changed account waits for review) or Missing.</summary>
    private async Task<string> AccountStatusAsync(long providerId, CancellationToken ct)
    {
        var statuses = await db.Set<PayoutAccount>().AsNoTracking()
            .Where(a => a.ProviderId == providerId
                        && (a.Status == PayoutAccountStatus.Active || a.Status == PayoutAccountStatus.PendingReview))
            .Select(a => a.Status).ToListAsync(ct).ConfigureAwait(false);
        return statuses.Contains(PayoutAccountStatus.PendingReview) ? nameof(PayoutAccountStatus.PendingReview)
            : statuses.Contains(PayoutAccountStatus.Active) ? nameof(PayoutAccountStatus.Active)
            : "Missing";
    }

    /// <summary>
    /// One row per completed booking with money (commission row), plus one per cancellation fee (no commission,
    /// FR-PAY-018). With no range: only rows not yet paid out or settled, for the next-payout estimate.
    /// </summary>
    private async Task<List<EarningRow>> RowsAsync(long providerId, DateOnly? start, DateOnly? end, string language,
        bool withMembers, CancellationToken ct)
    {
        DateTime? fromUtc = null, toUtc = null;
        if (start is { } s && end is { } e)
        {
            (fromUtc, toUtc) = Utc(s, e);
        }

        var completed = await (from commission in db.Set<Commission>().AsNoTracking()
                               join booking in db.Set<Booking>().AsNoTracking() on commission.BookingId equals booking.Id
                               join service in db.Set<Service>().AsNoTracking() on booking.ServiceId equals service.Id
                               where booking.ProviderId == providerId && commission.Status != CommissionStatus.Reversed
                                     && (fromUtc == null || (booking.CompletedAt >= fromUtc && booking.CompletedAt < toUtc))
                               select new
                               {
                                   booking.Id, booking.PublicId, booking.BookingNumber, booking.HasOpenDispute,
                                   At = booking.CompletedAt!.Value, service.NameEn, service.NameNe,
                                   booking.PaymentMethod, commission.GrossAmount, commission.CommissionPercent,
                                   commission.CommissionAmount, commission.NetAmount, commission.Status,
                               })
            .ToListAsync(ct).ConfigureAwait(false);

        var fees = await (from item in db.Set<Payment>().AsNoTracking()
                          join booking in db.Set<Booking>().AsNoTracking() on item.BookingId equals booking.Id
                          join service in db.Set<Service>().AsNoTracking() on booking.ServiceId equals service.Id
                          where booking.ProviderId == providerId && item.Purpose == PaymentPurpose.CancellationFee
                                && BookingCharges.LiveStatuses.Contains(item.Status)
                                && (fromUtc == null || (booking.CancelledAt >= fromUtc && booking.CancelledAt < toUtc))
                          select new
                          {
                              booking.Id, booking.PublicId, booking.BookingNumber, booking.HasOpenDispute,
                              At = booking.CancelledAt!.Value, service.NameEn, service.NameNe, item.Method,
                              item.Amount,
                          })
            .ToListAsync(ct).ConfigureAwait(false);

        var bookingIds = completed.Select(c => c.Id).Concat(fees.Select(f => f.Id)).Distinct().ToList();
        var items = await db.Set<Payment>().AsNoTracking().Where(p => bookingIds.Contains(p.BookingId))
            .Select(p => new { p.BookingId, p.Purpose, p.Status, p.Id }).ToListAsync(ct).ConfigureAwait(false);
        var paidOut = await PaidOutAsync(providerId, bookingIds, ct).ConfigureAwait(false);
        var accountReady = await AccountStatusAsync(providerId, ct).ConfigureAwait(false) == nameof(PayoutAccountStatus.Active);
        var members = withMembers
            ? await lookups.MembersAsync(bookingIds, ct).ConfigureAwait(false)
            : [];

        string PaymentStatusOf(long bookingId, bool fee)
        {
            var mine = items.Where(i => i.BookingId == bookingId
                                        && (fee ? i.Purpose == PaymentPurpose.CancellationFee
                                                : i.Purpose != PaymentPurpose.CancellationFee)).ToList();
            var live = mine.Where(i => BookingCharges.LiveStatuses.Contains(i.Status)).ToList();
            if (live.Count == 0)
            {
                return mine.Count == 0 ? nameof(PaymentStatus.Pending) : mine.MaxBy(i => i.Id)!.Status.ToString();
            }

            var open = live.FirstOrDefault(i => i.Status != PaymentStatus.Paid);
            return (open?.Status ?? PaymentStatus.Paid).ToString();
        }

        string OnlineStatus(long bookingId, bool disputed) =>
            paidOut.ContainsKey(bookingId) ? IncludedInPayout
            : disputed ? OnHoldDispute
            : accountReady ? Pending
            : OnHoldAccountReview;

        var rows = new List<EarningRow>();
        foreach (var c in completed)
        {
            var paymentStatus = PaymentStatusOf(c.Id, fee: false);
            var payoutStatus = c.PaymentMethod == PaymentMethod.Cash
                ? paymentStatus != nameof(PaymentStatus.Paid) ? Pending
                : c.Status == CommissionStatus.Settled || c.CommissionAmount == 0 ? Settled
                : CommissionOwed
                : OnlineStatus(c.Id, c.HasOpenDispute);
            rows.Add(new EarningRow(c.PublicId, c.BookingNumber, DateTime.SpecifyKind(c.At, DateTimeKind.Utc),
                LocalText.Pick(language, c.NameEn, c.NameNe) ?? c.NameEn, c.PaymentMethod.ToString(), c.GrossAmount,
                c.CommissionPercent, c.CommissionAmount, c.NetAmount, paymentStatus, payoutStatus,
                paidOut.GetValueOrDefault(c.Id), members.TryGetValue(c.Id, out var m) ? m.Ref : null));
        }

        foreach (var f in fees)
        {
            var paymentStatus = PaymentStatusOf(f.Id, fee: true);
            var payoutStatus = f.Method == PaymentMethod.Cash
                ? paymentStatus == nameof(PaymentStatus.Paid) ? Settled : Pending
                : OnlineStatus(f.Id, f.HasOpenDispute);
            rows.Add(new EarningRow(f.PublicId, f.BookingNumber, DateTime.SpecifyKind(f.At, DateTimeKind.Utc),
                LocalText.Pick(language, f.NameEn, f.NameNe) ?? f.NameEn, f.Method.ToString(), f.Amount, 0, 0,
                f.Amount, paymentStatus, payoutStatus, paidOut.GetValueOrDefault(f.Id),
                members.TryGetValue(f.Id, out var m) ? m.Ref : null));
        }

        if (start is null)
        {
            rows = rows.Where(r => r.PayoutStatus is not (IncludedInPayout or Settled)).ToList();
        }

        return rows.OrderByDescending(r => r.CompletedAtUtc).ThenBy(r => r.BookingNumber, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Bookings already in a payout (their ProviderPayable line carries it, not reversed) and its date.</summary>
    private async Task<Dictionary<long, DateOnly?>> PaidOutAsync(long providerId, List<long> bookingIds,
        CancellationToken ct)
    {
        var payable = await accounts.IdOfAsync(LedgerAccountType.ProviderPayable, providerId, ct).ConfigureAwait(false);
        var rows = await (from entry in db.Set<LedgerEntry>().AsNoTracking()
                          join payout in db.Set<Payout>().AsNoTracking() on entry.PayoutId equals payout.Id
                          join run in db.Set<PayoutRun>().AsNoTracking() on payout.PayoutRunId equals run.Id
                          where entry.AccountId == payable && entry.BookingId != null
                                && bookingIds.Contains(entry.BookingId!.Value)
                          select new
                          {
                              BookingId = entry.BookingId!.Value, payout.PaidAt, run.PeriodEnd,
                              Net = entry.Debit - entry.Credit,
                          })
            .ToListAsync(ct).ConfigureAwait(false);

        // A payout that failed after it was recorded is reversed (L-11), so it no longer counts.
        return rows.GroupBy(r => r.BookingId).Where(g => g.Sum(r => r.Net) > 0).ToDictionary(g => g.Key, g =>
        {
            var last = g.OrderByDescending(r => r.PeriodEnd).First();
            return (DateOnly?)(last.PaidAt is { } paid ? SlotGrid.NepalDateOf(paid) : last.PeriodEnd.AddDays(1));
        });
    }

    /// <summary>Refunds taken back from the provider: their ProviderPayable debits with a refund (L-6b, step 9.5).</summary>
    private async Task<IReadOnlyList<EarningDeduction>> DeductionsAsync(long providerId, DateOnly start, DateOnly end,
        CancellationToken ct)
    {
        var (fromUtc, toUtc) = Utc(start, end);
        var payable = await accounts.IdOfAsync(LedgerAccountType.ProviderPayable, providerId, ct).ConfigureAwait(false);
        var rows = await (from entry in db.Set<LedgerEntry>().AsNoTracking()
                          join booking in db.Set<Booking>().AsNoTracking() on entry.BookingId equals booking.Id
                          where entry.AccountId == payable && entry.RefundId != null && entry.PostedAt >= fromUtc
                                && entry.PostedAt < toUtc
                          group entry by new { entry.RefundId, booking.BookingNumber } into g
                          select new { g.Key.BookingNumber, Amount = g.Sum(e => e.Debit - e.Credit) })
            .ToListAsync(ct).ConfigureAwait(false);
        return rows.Where(r => r.Amount != 0)
            .Select(r => new EarningDeduction("RefundRecovered", r.BookingNumber, -r.Amount, null)).ToList();
    }

    private static string? HoldReasonOf(Payout payout, PayoutAccount? account) =>
        payout.Status != PayoutStatus.Held ? null
        : account is null ? "NoPayoutAccount"
        : account.Status == PayoutAccountStatus.PendingReview ? "AccountUnderReview"
        : "OpenDispute";

    private static double? Median(IEnumerable<double> values)
    {
        var sorted = values.Where(v => v >= 0).Order().ToList();
        if (sorted.Count == 0)
        {
            return null;
        }

        var middle = sorted.Count / 2;
        var median = sorted.Count % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
        return Math.Round(median, 1, MidpointRounding.AwayFromZero);
    }
}
