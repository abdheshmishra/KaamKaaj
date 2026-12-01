using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Providers.Contracts;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

/// <summary>
/// When a provider works: weekly hours, days off and on/off duty. Individual workers manage their own; company
/// admins manage the company's hours and closed days; company members manage only their own hours, days off and
/// duty. Changes never cancel jobs that were already accepted or assigned.
/// </summary>
public sealed class ProviderScheduleService(
    IAppDbContext db,
    IClock clock,
    ICurrentUser currentUser,
    CurrentProviderLookup providers)
{
    private const int MaxDaysOffPerEntry = 30;
    private const int DefaultDaysOffWindow = 90;

    /// <summary>
    /// Weekly hours. Not "self": the provider's or company's hours. "Self": a company member's own hours, which
    /// fall back to the company's hours when the member has none.
    /// </summary>
    public async Task<WeeklyAvailability> GetWeeklyHoursAsync(bool self, CancellationToken ct)
    {
        if (!self)
        {
            var provider = await providers.FindMyProviderAsync(ct).ConfigureAwait(false);
            return await HoursOfAsync(provider, null, provider.RowVersion, ct).ConfigureAwait(false);
        }

        var (company, membership) = await providers.FindMyWorkplaceAsync(ct).ConfigureAwait(false);
        return await HoursOfAsync(company, membership, membership?.RowVersion ?? company.RowVersion, ct)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Replaces the weekly hours. An empty week means no bookable slots; a member may follow the company's hours.
    /// </summary>
    public async Task<WeeklyAvailability> UpdateWeeklyHoursAsync(bool self, AvailabilityUpdate input, string? ifMatch,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        Provider provider;
        CompanyMember? membership = null;
        if (self)
        {
            (provider, membership) = await providers.FindMyWorkplaceAsync(ct).ConfigureAwait(false);
            Concurrency.Require(ifMatch, Concurrency.ETag(membership?.RowVersion ?? provider.RowVersion));
        }
        else
        {
            provider = await providers.FindMyProviderAsync(ct).ConfigureAwait(false);
            Concurrency.Require(ifMatch, Concurrency.ETag(provider.RowVersion));
        }

        // A member who follows the company's hours keeps no hours of their own.
        var parsed = input.FollowCompanyHours == true && membership is not null
            ? new WeeklyHours.Parsed([], [])
            : WeeklyHours.Parse(input.Weekly!, allowEmptyWeek: true);
        await ProviderSetupWriter.ReplaceWeeklyHoursAsync(db, provider.Id, membership?.UserId, parsed.Ranges, ct)
            .ConfigureAwait(false);
        if (membership is not null)
        {
            db.MarkChanged(membership);
        }

        db.MarkChanged(provider);
        await db.SaveOrReportConflictAsync(ct).ConfigureAwait(false);
        return await HoursOfAsync(provider, membership, membership?.RowVersion ?? provider.RowVersion, ct)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Days off in a date range (default: today and the next 90 days). Company: the company's closed days.
    /// </summary>
    public async Task<DaysOffList> GetDaysOffAsync(bool company, DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var start = from ?? NepalCalendar.Today(clock);
        var end = to ?? start.AddDays(DefaultDaysOffWindow);
        if (end < start)
        {
            throw ProviderErrors.Field("to", "END_BEFORE_START");
        }

        var (providerId, memberUserId) = await DaysOffOwnerAsync(company, ct).ConfigureAwait(false);
        var items = await db.Set<DayOff>().AsNoTracking()
            .Where(d => d.ProviderId == providerId
                        && d.MemberUserId == memberUserId
                        && d.IsActive
                        && d.OffDate >= start
                        && d.OffDate <= end)
            .OrderBy(d => d.OffDate)
            .Select(d => new DayOffItem(d.PublicId, d.OffDate, d.Note))
            .ToListAsync(ct).ConfigureAwait(false);
        return new DaysOffList(items);
    }

    /// <summary>
    /// Adds one row per date (up to 30 days per entry, not in the past). Dates that are already off stay as they
    /// are; a removed day is shown again by re-using its row.
    /// </summary>
    public async Task<DaysOffAdded> AddDaysOffAsync(DayOffInput input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var from = input.FromDate!.Value;
        var to = input.ToDate ?? from;
        if (from < NepalCalendar.Today(clock))
        {
            throw ProviderErrors.Field("fromDate", "DATE_IN_PAST", "Days off can't be in the past.");
        }

        if (to.DayNumber - from.DayNumber + 1 > MaxDaysOffPerEntry)
        {
            throw ProviderErrors.Field("toDate", "RANGE_TOO_LONG", $"Add at most {MaxDaysOffPerEntry} days at a time.");
        }

        var (providerId, memberUserId) = await DaysOffOwnerAsync(input.Scope == "Company", ct).ConfigureAwait(false);
        var existing = await db.Set<DayOff>()
            .Where(d => d.ProviderId == providerId
                        && d.MemberUserId == memberUserId
                        && d.OffDate >= from
                        && d.OffDate <= to)
            .ToListAsync(ct).ConfigureAwait(false);
        var note = InputText.TrimOrNull(input.Note);
        var added = new List<DayOff>();
        for (var date = from; date <= to; date = date.AddDays(1))
        {
            added.Add(MarkDayOff(providerId, memberUserId, date, note, existing));
        }

        await db.SaveOrReportConflictAsync(ct).ConfigureAwait(false);
        // Accepted jobs on these days are not cancelled. Bookings do not exist yet, so the overlap count is 0 for now.
        var items = added.Select(d => new DayOffItem(d.PublicId, d.OffDate, d.Note)).ToList();
        return new DaysOffAdded(items, OverlappingBookingCount: 0);
    }

    /// <summary>
    /// Removes the caller's own day off, or (for company admins) a company closed day. The row is hidden, not
    /// deleted, so history is kept.
    /// </summary>
    public async Task RemoveDayOffAsync(Guid dayOffId, bool isCompanyAdmin, CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        var (provider, membership) = await providers.FindMyWorkplaceAsync(ct).ConfigureAwait(false);
        var row = await db.Set<DayOff>()
            .FirstOrDefaultAsync(d => d.PublicId == dayOffId && d.ProviderId == provider.Id && d.IsActive, ct)
            .ConfigureAwait(false);
        if (row is null || !MayRemove(row, membership, userId, isCompanyAdmin))
        {
            throw AppException.NotFound();
        }

        row.IsActive = false;
        await db.SaveOrReportConflictAsync(ct).ConfigureAwait(false);
    }

    public async Task<DutyStatus> GetDutyAsync(CancellationToken ct)
    {
        var (provider, membership) = await providers.FindMyWorkplaceAsync(ct).ConfigureAwait(false);
        return DutyOf(provider, membership);
    }

    /// <summary>Going off duty only stops new work; accepted and assigned jobs stay.</summary>
    public async Task<DutyStatus> UpdateDutyAsync(DutyInput input, string? ifMatch, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var (provider, membership) = await providers.FindMyWorkplaceAsync(ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, DutyOf(provider, membership).Etag);
        if (membership is null)
        {
            provider.IsOnDuty = input.IsOnDuty!.Value;
        }
        else
        {
            membership.IsOnDuty = input.IsOnDuty!.Value;
        }

        await db.SaveOrReportConflictAsync(ct).ConfigureAwait(false);
        return DutyOf(provider, membership);
    }

    private async Task<WeeklyAvailability> HoursOfAsync(Provider provider, CompanyMember? membership, byte[] rowVersion,
        CancellationToken ct)
    {
        var rules = await ActiveRulesAsync(provider.Id, membership?.UserId, ct).ConfigureAwait(false);
        var followsCompanyHours = false;
        if (membership is not null && rules.Count == 0)
        {
            // A member without hours of their own works the company's hours.
            followsCompanyHours = true;
            rules = await ActiveRulesAsync(provider.Id, null, ct).ConfigureAwait(false);
        }

        var scope = membership is null ? "Provider" : "Self";
        return new WeeklyAvailability(scope, followsCompanyHours, WeeklyHours.ToDays(rules))
        {
            Etag = Concurrency.ETag(rowVersion),
        };
    }

    private Task<List<AvailabilityRule>> ActiveRulesAsync(long providerId, long? memberUserId, CancellationToken ct) =>
        db.Set<AvailabilityRule>().AsNoTracking()
            .Where(r => r.ProviderId == providerId && r.MemberUserId == memberUserId && r.IsActive)
            .ToListAsync(ct);

    /// <summary>Whose days off: the company's closed days (company admins), or the caller's own.</summary>
    private async Task<(long ProviderId, long? MemberUserId)> DaysOffOwnerAsync(bool company, CancellationToken ct)
    {
        if (company)
        {
            // The company admin's company; the controller has already checked the CompanyAdmin policy.
            var provider = await providers.FindMyProviderAsync(ct).ConfigureAwait(false);
            return (provider.Id, null);
        }

        var (workplace, membership) = await providers.FindMyWorkplaceAsync(ct).ConfigureAwait(false);
        return (workplace.Id, membership?.UserId);
    }

    private DayOff MarkDayOff(long providerId, long? memberUserId, DateOnly date, string? note, List<DayOff> existing)
    {
        var row = existing.FirstOrDefault(d => d.OffDate == date);
        if (row is null)
        {
            row = new DayOff { ProviderId = providerId, MemberUserId = memberUserId, OffDate = date, Note = note };
            db.Set<DayOff>().Add(row);
        }
        else if (!row.IsActive)
        {
            row.IsActive = true;
            row.Note = note;
        }

        return row;
    }

    /// <summary>
    /// An individual worker removes their own days. A company member removes their own days; a company admin may
    /// also remove company closed days.
    /// </summary>
    private static bool MayRemove(DayOff row, CompanyMember? membership, long userId, bool isCompanyAdmin) =>
        membership is null
            ? row.MemberUserId == null
            : row.MemberUserId == userId || (row.MemberUserId == null && isCompanyAdmin);

    private static DutyStatus DutyOf(Provider provider, CompanyMember? membership) =>
        membership is null
            ? new DutyStatus("Individual", provider.IsOnDuty) { Etag = Concurrency.ETag(provider.RowVersion) }
            : new DutyStatus("Member", membership.IsOnDuty) { Etag = Concurrency.ETag(membership.RowVersion) };
}
