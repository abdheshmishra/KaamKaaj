using System.Globalization;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Payments;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Payments;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Application.Operations;

public sealed record DashboardCard(string Key, int Count, IReadOnlyDictionary<string, int>? Split, long? OldestAgeMinutes,
    AdminDrillDown DrillDown);

public sealed record DashboardFigure(decimal Value, AdminDrillDown? DrillDown, IReadOnlyDictionary<string, int>? ByParty = null);

public sealed record DashboardStatusCount(string Status, int Count);

public sealed record DashboardView(DateTime GeneratedAtUtc, IReadOnlyList<DashboardCard> NeedsAction,
    IReadOnlyDictionary<string, DashboardFigure> Kpis, IReadOnlyList<DashboardStatusCount> ActiveByStatus);

/// <summary>What the caller may see on the dashboard: one flag per target list's permission.</summary>
public sealed record DashboardAccess(bool Kyc, bool Cases, bool Bookings, bool Payments, bool Flags, bool Users);

/// <summary>
/// The admin dashboard (API §4, AD-01, step 10.5, D-119): needs-action queues now, KPIs for a date range, and active
/// bookings by status. Every figure is computed with the same filter as the list it links to, and a card is left out
/// when the caller can't open that list.
/// </summary>
public sealed class DashboardService(IAppDbContext db, IClock clock, PayoutMath payouts)
{
    private static readonly CaseStatus[] OpenCase = [CaseStatus.Open, CaseStatus.UnderReview, CaseStatus.AwaitingInformation];
    private static readonly ApplicationStatus[] PendingKyc = [ApplicationStatus.Submitted, ApplicationStatus.UnderReview];

    public async Task<DashboardView> GetAsync(DateOnly from, DateOnly to, DashboardAccess access, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(access);
        var now = clock.UtcNow.UtcDateTime;
        var cards = new List<DashboardCard>();
        if (access.Kyc)
        {
            var pending = await db.Set<ProviderApplication>().AsNoTracking().Where(a => PendingKyc.Contains(a.Status))
                .Select(a => new { a.Type, a.SubmittedAt }).ToListAsync(ct).ConfigureAwait(false);
            cards.Add(new DashboardCard("pendingKyc", pending.Count, new Dictionary<string, int>
            {
                ["workers"] = pending.Count(a => a.Type == ApplicationType.Individual),
                ["companies"] = pending.Count(a => a.Type == ApplicationType.Company),
                ["members"] = pending.Count(a => a.Type == ApplicationType.Member),
                ["idChanges"] = pending.Count(a => a.Type == ApplicationType.IdChange),
            }, Age(pending.Min(a => a.SubmittedAt), now), new AdminDrillDown("kyc-applications", "status=Submitted,UnderReview")));
        }

        if (access.Cases)
        {
            var open = db.Set<SupportCase>().AsNoTracking().Where(c => OpenCase.Contains(c.Status));
            cards.Add(await CaseCardAsync("openCases", open, now, "status=Open,UnderReview,AwaitingInformation", ct).ConfigureAwait(false));
            cards.Add(await CaseCardAsync("unassignedCases",
                db.Set<SupportCase>().AsNoTracking().Where(c => c.Status == CaseStatus.Open && c.AssignedToUserId == null), now,
                "assignee=none&status=Open", ct).ConfigureAwait(false));
            cards.Add(await CaseCardAsync("completionFollowUps", open.Where(c => c.Type == CaseType.CompletionFollowUp), now,
                "type=CompletionFollowUp&status=Open,UnderReview,AwaitingInformation", ct).ConfigureAwait(false));
        }

        if (access.Bookings)
        {
            var until = now.AddHours(2);
            var unassigned = await db.Set<Booking>().AsNoTracking().Where(b =>
                    (b.Status == BookingStatus.Accepted || b.Status == BookingStatus.QuotationApproved)
                    && b.SlotStart <= until
                    && db.Set<Provider>().Any(p => p.Id == b.ProviderId && p.Type == ProviderType.Company)
                    && !db.Set<BookingAssignment>().Any(a => a.BookingId == b.Id && a.IsActive && a.MemberUserId != null))
                .Select(b => b.CreatedAt).ToListAsync(ct).ConfigureAwait(false);
            cards.Add(new DashboardCard("companyJobsUnassigned", unassigned.Count, null,
                Age(unassigned.Count == 0 ? null : unassigned.Min(), now), new AdminDrillDown("bookings", "unassignedWithinHours=2")));
        }

        if (access.Payments)
        {
            var exceptions = await db.Set<ReconciliationException>().AsNoTracking()
                .Where(e => e.Status == ReconciliationStatus.Open).Select(e => e.CreatedAt).ToListAsync(ct).ConfigureAwait(false);
            cards.Add(new DashboardCard("paymentExceptions", exceptions.Count, null,
                Age(exceptions.Count == 0 ? null : exceptions.Min(), now), new AdminDrillDown("payments/reconciliation", "status=Open")));
            cards.Add(new DashboardCard("payoutsDue", await PayableCountAsync(ct).ConfigureAwait(false), null, null,
                new AdminDrillDown("payouts/balances", "payable=true")));
        }

        if (access.Flags)
        {
            var flags = await db.Set<FraudFlag>().AsNoTracking().Where(f => f.Status == FraudFlagStatus.Open)
                .Select(f => f.CreatedAt).ToListAsync(ct).ConfigureAwait(false);
            cards.Add(new DashboardCard("openFraudFlags", flags.Count, null,
                Age(flags.Count == 0 ? null : flags.Min(), now), new AdminDrillDown("fraud-flags", "status=Open")));
        }

        var start = NepalCalendar.StartOfDayUtc(from);
        var end = NepalCalendar.StartOfDayUtc(to.AddDays(1));
        string[] span = [Day(from), Day(to)];
        var kpis = new Dictionary<string, DashboardFigure>();
        if (access.Users)
        {
            var joined = await db.Set<User>().AsNoTracking().CountAsync(u => !u.IsStaff && u.CreatedAt >= start && u.CreatedAt < end, ct)
                .ConfigureAwait(false);
            kpis["newUsers"] = new DashboardFigure(joined, new AdminDrillDown("users", $"joinedFrom={span[0]}&joinedTo={span[1]}"));
        }

        var statuses = new List<DashboardStatusCount>();
        if (access.Bookings)
        {
            var completed = db.Set<Booking>().AsNoTracking()
                .Where(b => b.Status == BookingStatus.Completed && b.CompletedAt >= start && b.CompletedAt < end);
            var completedFilter = $"status=Completed&completedFrom={span[0]}&completedTo={span[1]}";
            kpis["completedBookings"] = new DashboardFigure(await completed.CountAsync(ct).ConfigureAwait(false),
                new AdminDrillDown("bookings", completedFilter));
            kpis["gmv"] = new DashboardFigure(await completed.SumAsync(b => b.FinalAmount ?? 0, ct).ConfigureAwait(false),
                new AdminDrillDown("bookings", completedFilter));
            var cancelled = await db.Set<Booking>().AsNoTracking()
                .Where(b => b.Status == BookingStatus.Cancelled && b.CancelledAt >= start && b.CancelledAt < end)
                .GroupBy(b => b.CancelledByRole).Select(g => new { Role = g.Key, Count = g.Count() }).ToListAsync(ct)
                .ConfigureAwait(false);
            var byParty = cancelled.GroupBy(c => Party(c.Role)).ToDictionary(g => g.Key, g => g.Sum(c => c.Count));
            kpis["cancellations"] = new DashboardFigure(cancelled.Sum(c => c.Count),
                new AdminDrillDown("bookings", $"status=Cancelled&cancelledFrom={span[0]}&cancelledTo={span[1]}"), byParty);
            var active = await db.Set<Booking>().AsNoTracking().Where(b => AreasAndReasonsService.Active.Contains(b.Status))
                .GroupBy(b => b.Status).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct).ConfigureAwait(false);
            kpis["activeBookings"] = new DashboardFigure(active.Sum(a => a.Count), null);
            statuses = active.OrderBy(a => a.Key).Select(a => new DashboardStatusCount(a.Key.ToString(), a.Count)).ToList();
        }

        return new DashboardView(now, cards, kpis, statuses);
    }

    /// <summary>Providers whose next payout would pay them something (payable less deductions above zero).</summary>
    internal async Task<int> PayableCountAsync(CancellationToken ct)
    {
        var count = 0;
        foreach (var providerId in await payouts.ProvidersWithMoneyAsync(ct).ConfigureAwait(false))
        {
            var position = await payouts.PositionAsync(providerId, null, ct).ConfigureAwait(false);
            if (position.Payable - position.CashCommissionOwed - Math.Max(0, position.RecoveryPending) > 0)
            {
                count++;
            }
        }

        return count;
    }

    private static async Task<DashboardCard> CaseCardAsync(string key, IQueryable<SupportCase> cases, DateTime now, string query,
        CancellationToken ct)
    {
        var created = await cases.Select(c => c.CreatedAt).ToListAsync(ct).ConfigureAwait(false);
        return new DashboardCard(key, created.Count, null, Age(created.Count == 0 ? null : created.Min(), now),
            new AdminDrillDown("cases", query));
    }

    private static string Party(string? role) => role switch
    {
        ActorRoles.Customer => "Customer",
        ActorRoles.Provider or ActorRoles.CompanyAdmin or ActorRoles.Member => "Provider",
        ActorRoles.Admin or ActorRoles.Support => "Admin",
        _ => "System",
    };

    private static long? Age(DateTime? since, DateTime now) =>
        since is { } at ? (long)Math.Max(0, (now - at).TotalMinutes) : null;

    internal static string Day(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
