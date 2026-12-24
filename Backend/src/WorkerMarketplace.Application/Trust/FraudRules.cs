using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Application.Trust.Contracts;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Payments;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Application.Trust;

/// <summary>
/// The basic automatic rules (FR-TRS-004, step 10.4, D-118). They only raise a flag for staff to look at — nobody is
/// restricted, told or ranked lower. A rule raises at most one open flag of its kind per person or provider, and after
/// a flag of that kind is closed it counts only events that happened since. Limits are admin settings (D-119).
/// </summary>
public sealed class FraudRules(IAppDbContext db, IClock clock, AuditTrail audit,
    Microsoft.Extensions.Options.IOptions<Operations.Settings.RuleOptions> rules)
{
    public const string ManyCancellations = "many-cancellations";
    public const string CashMismatch = "cash-mismatch";
    public const string OtpFailures = "otp-failures";

    private int CustomerCancelLimit => rules.Value.FraudCustomerCancelLimit;
    private TimeSpan CustomerCancelWindow => TimeSpan.FromDays(rules.Value.FraudCustomerCancelDays);
    private int ProviderCancelLimit => rules.Value.FraudProviderCancelLimit;
    private TimeSpan ProviderCancelWindow => TimeSpan.FromDays(rules.Value.FraudProviderCancelDays);
    private int CashMismatchLimit => rules.Value.FraudCashMismatchLimit;
    private TimeSpan CashMismatchWindow => TimeSpan.FromDays(rules.Value.FraudCashMismatchDays);
    private int OtpFailureLimit => rules.Value.FraudOtpFailureLimit;
    private TimeSpan OtpWindow => TimeSpan.FromHours(rules.Value.FraudOtpFailureHours);

    internal static readonly string[] ProviderRoles = [ActorRoles.Provider, ActorRoles.CompanyAdmin, ActorRoles.Member];

    /// <summary>Runs every rule once and saves the flags raised.</summary>
    public async Task<FraudRuleRun> RunAsync(CancellationToken ct)
    {
        var now = clock.UtcNow.UtcDateTime;
        var customerCancels = await CustomerCancellationsAsync(now, ct).ConfigureAwait(false);
        var providerCancels = await ProviderCancellationsAsync(now, ct).ConfigureAwait(false);
        var mismatches = await CashMismatchesAsync(now, ct).ConfigureAwait(false);
        var otp = await OtpFailuresAsync(now, ct).ConfigureAwait(false);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return new FraudRuleRun(customerCancels + providerCancels, mismatches, otp);
    }

    private async Task<int> CustomerCancellationsAsync(DateTime now, CancellationToken ct)
    {
        var since = now - CustomerCancelWindow;
        var limit = CustomerCancelLimit;
        var candidates = await db.Set<Booking>().AsNoTracking()
            .Where(b => b.CancelledByRole == ActorRoles.Customer && b.CancelledAt >= since)
            .GroupBy(b => b.CustomerUserId)
            .Where(g => g.Count() >= limit)
            .Select(g => g.Key).ToListAsync(ct).ConfigureAwait(false);
        var raised = 0;
        foreach (var userId in candidates)
        {
            var start = await StartAsync(ManyCancellations, userId, null, since, ct).ConfigureAwait(false);
            if (start is null)
            {
                continue;
            }

            var count = await db.Set<Booking>().AsNoTracking().CountAsync(b => b.CustomerUserId == userId
                && b.CancelledByRole == ActorRoles.Customer && b.CancelledAt >= start, ct).ConfigureAwait(false);
            if (count >= CustomerCancelLimit)
            {
                Raise(ManyCancellations, FraudFlagSeverity.Medium, userId, null,
                    $"{count} bookings cancelled by the customer in {CustomerCancelWindow.Days} days.");
                raised++;
            }
        }

        return raised;
    }

    private async Task<int> ProviderCancellationsAsync(DateTime now, CancellationToken ct)
    {
        var since = now - ProviderCancelWindow;
        var limit = ProviderCancelLimit;
        var candidates = await db.Set<Booking>().AsNoTracking()
            .Where(b => ProviderRoles.Contains(b.CancelledByRole!) && b.CancelledAt >= since)
            .GroupBy(b => b.ProviderId)
            .Where(g => g.Count() >= limit)
            .Select(g => g.Key).ToListAsync(ct).ConfigureAwait(false);
        var raised = 0;
        foreach (var providerId in candidates)
        {
            var start = await StartAsync(ManyCancellations, null, providerId, since, ct).ConfigureAwait(false);
            if (start is null)
            {
                continue;
            }

            var count = await db.Set<Booking>().AsNoTracking().CountAsync(b => b.ProviderId == providerId
                && ProviderRoles.Contains(b.CancelledByRole!) && b.CancelledAt >= start, ct).ConfigureAwait(false);
            if (count >= ProviderCancelLimit)
            {
                Raise(ManyCancellations, FraudFlagSeverity.Medium, null, providerId,
                    $"{count} bookings cancelled by the provider in {ProviderCancelWindow.Days} days.");
                raised++;
            }
        }

        return raised;
    }

    private IQueryable<long> MismatchProviders(DateTime since) =>
        from e in db.Set<ReconciliationException>().AsNoTracking()
        join p in db.Set<Payment>().AsNoTracking() on e.PaymentId equals p.Id
        join b in db.Set<Booking>().AsNoTracking() on p.BookingId equals b.Id
        where e.ExceptionType == ReconciliationExceptionType.CashMismatch && e.CreatedAt >= since
        select b.ProviderId;

    private async Task<int> CashMismatchesAsync(DateTime now, CancellationToken ct)
    {
        var since = now - CashMismatchWindow;
        var limit = CashMismatchLimit;
        var candidates = await MismatchProviders(since).GroupBy(id => id).Where(g => g.Count() >= limit)
            .Select(g => g.Key).ToListAsync(ct).ConfigureAwait(false);
        var raised = 0;
        foreach (var providerId in candidates)
        {
            var start = await StartAsync(CashMismatch, null, providerId, since, ct).ConfigureAwait(false);
            if (start is null)
            {
                continue;
            }

            var count = await MismatchProviders(start.Value).CountAsync(id => id == providerId, ct).ConfigureAwait(false);
            if (count >= CashMismatchLimit)
            {
                Raise(CashMismatch, FraudFlagSeverity.High, null, providerId,
                    $"{count} cash mismatches in {CashMismatchWindow.Days} days.");
                raised++;
            }
        }

        return raised;
    }

    private async Task<int> OtpFailuresAsync(DateTime now, CancellationToken ct)
    {
        var since = now - OtpWindow;
        var limit = OtpFailureLimit;
        var candidates = await db.Set<OtpRequest>().AsNoTracking()
            .Where(o => o.UserId != null && o.CreatedAt >= since && o.AttemptCount > 0)
            .GroupBy(o => o.UserId!.Value)
            .Where(g => g.Sum(o => (int)o.AttemptCount) >= limit)
            .Select(g => g.Key).ToListAsync(ct).ConfigureAwait(false);
        var raised = 0;
        foreach (var userId in candidates)
        {
            var start = await StartAsync(OtpFailures, userId, null, since, ct).ConfigureAwait(false);
            if (start is null)
            {
                continue;
            }

            var wrong = await db.Set<OtpRequest>().AsNoTracking()
                .Where(o => o.UserId == userId && o.CreatedAt >= start)
                .SumAsync(o => (int)o.AttemptCount, ct).ConfigureAwait(false);
            if (wrong >= OtpFailureLimit)
            {
                Raise(OtpFailures, FraudFlagSeverity.Low, userId, null,
                    $"{wrong} wrong sign-in codes in {OtpWindow.TotalHours:0} hours.");
                raised++;
            }
        }

        return raised;
    }

    /// <summary>
    /// Where counting starts for this subject: null when it already has an open flag of this kind (nothing to raise),
    /// otherwise the later of the window start and the moment the last such flag was closed.
    /// </summary>
    private async Task<DateTime?> StartAsync(string type, long? userId, long? providerId, DateTime since,
        CancellationToken ct)
    {
        var same = db.Set<FraudFlag>().AsNoTracking()
            .Where(f => f.FlagType == type && f.Source == FraudFlagSource.Rule
                        && f.SubjectUserId == userId && f.ProviderId == providerId);
        if (await same.AnyAsync(f => f.Status == FraudFlagStatus.Open, ct).ConfigureAwait(false))
        {
            return null;
        }

        var closed = await same.MaxAsync(f => f.ResolvedAt, ct).ConfigureAwait(false);
        // Events up to the close were looked at then; count from just after it (stored times keep whole milliseconds at
        // best, so a second is a safe step).
        return closed is { } at && at >= since ? at.AddSeconds(1) : since;
    }

    private void Raise(string type, FraudFlagSeverity severity, long? userId, long? providerId, string note)
    {
        var flag = new FraudFlag
        {
            SubjectUserId = userId,
            ProviderId = providerId,
            FlagType = type,
            Source = FraudFlagSource.Rule,
            Severity = severity,
            Status = FraudFlagStatus.Open,
            Note = note,
        };
        db.Set<FraudFlag>().Add(flag);
        audit.Add("fraud-flag.create", FraudFlagService.EntityName, flag.PublicId.ToString(), null, ActorRoles.System,
            after: new { flag.FlagType, severity = severity.ToString(), source = "Rule" }, note: note);
    }
}
