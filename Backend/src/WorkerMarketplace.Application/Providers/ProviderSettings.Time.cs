using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

public sealed partial class ProviderSettings
{
    // ---------- days off ----------

    /// <summary>scope Self: my own days off. scope Company: company-wide closed days (company admins).</summary>
    public async Task<DaysOffList> DaysOffAsync(bool company, DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var start = from ?? TodayInNepal;
        var end = to ?? start.AddDays(90);
        if (end < start)
        {
            throw Field("to", "END_BEFORE_START");
        }

        var (providerId, memberUserId) = await DaysOffOwnerAsync(company, ct).ConfigureAwait(false);
        var items = await db.Set<DayOff>().AsNoTracking()
            .Where(d => d.ProviderId == providerId && d.MemberUserId == memberUserId && d.IsActive && d.LocalDate >= start && d.LocalDate <= end)
            .OrderBy(d => d.LocalDate).Select(d => new DayOffItem(d.PublicId, d.LocalDate, d.Note)).ToListAsync(ct).ConfigureAwait(false);
        return new DaysOffList(items);
    }

    /// <summary>One row per date (up to 30 days per entry, not in the past). Dates already off stay as they are.</summary>
    public async Task<DaysOffAdded> AddDaysOffAsync(DayOffInput input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var from = input.FromDate!.Value;
        var to = input.ToDate ?? from;
        if (from < TodayInNepal)
        {
            throw Field("fromDate", "DATE_IN_PAST", "Days off can't be in the past.");
        }

        if (to.DayNumber - from.DayNumber + 1 > MaxDaysOffRange)
        {
            throw Field("toDate", "RANGE_TOO_LONG", $"Add at most {MaxDaysOffRange} days at a time.");
        }

        var (providerId, memberUserId) = await DaysOffOwnerAsync(input.Scope == "Company", ct).ConfigureAwait(false);
        var existing = await db.Set<DayOff>()
            .Where(d => d.ProviderId == providerId && d.MemberUserId == memberUserId && d.LocalDate >= from && d.LocalDate <= to)
            .ToListAsync(ct).ConfigureAwait(false);
        var note = Clean(input.Note);
        var result = new List<DayOff>();
        for (var date = from; date <= to; date = date.AddDays(1))
        {
            var row = existing.FirstOrDefault(d => d.LocalDate == date);
            if (row is null)
            {
                row = new DayOff { ProviderId = providerId, MemberUserId = memberUserId, LocalDate = date, Note = note };
                db.Set<DayOff>().Add(row);
            }
            else if (!row.IsActive)
            {
                row.IsActive = true; // a removed day is shown again (its row is re-used)
                row.Note = note;
            }

            result.Add(row);
        }

        await SaveAsync(ct).ConfigureAwait(false);
        // Accepted jobs on these days are not cancelled (FR-COM-014); bookings arrive in Phase 4, so the count is 0 for now.
        return new DaysOffAdded(result.Select(d => new DayOffItem(d.PublicId, d.LocalDate, d.Note)).ToList(), OverlappingBookingCount: 0);
    }

    /// <summary>
    /// Removes a day off (own) or a company closed day (company admins). Hidden, not deleted (D-048, owner's rule — the API
    /// design said "row deleted").
    /// </summary>
    public async Task RemoveDayOffAsync(Guid dayOffId, bool isCompanyAdmin, CancellationToken ct)
    {
        var me = Me;
        var (provider, membership) = await MyWorkplaceAsync(ct).ConfigureAwait(false);
        var row = await db.Set<DayOff>().FirstOrDefaultAsync(d => d.PublicId == dayOffId && d.ProviderId == provider.Id && d.IsActive, ct)
            .ConfigureAwait(false);
        var allowed = row is not null && (membership is null
            ? row.MemberUserId == null                                 // individual worker's own day
            : row.MemberUserId == me || (row.MemberUserId == null && isCompanyAdmin)); // own day, or company day for admins
        if (!allowed)
        {
            throw AppException.NotFound();
        }

        row!.IsActive = false;
        await SaveAsync(ct).ConfigureAwait(false);
    }

    private async Task<(long ProviderId, long? MemberUserId)> DaysOffOwnerAsync(bool company, CancellationToken ct)
    {
        if (company)
        {
            var provider = await MyProviderAsync(ct).ConfigureAwait(false); // company admin's company (policy checked)
            return (provider.Id, null);
        }

        var (workplace, membership) = await MyWorkplaceAsync(ct).ConfigureAwait(false);
        return (workplace.Id, membership?.UserId);
    }

    // ---------- duty ----------

    public async Task<DutyStatus> DutyAsync(CancellationToken ct)
    {
        var (provider, membership) = await MyWorkplaceAsync(ct).ConfigureAwait(false);
        return Duty(provider, membership);
    }

    /// <summary>Off duty removes the person from new work only; accepted and assigned jobs stay (FR-COM-014).</summary>
    public async Task<DutyStatus> UpdateDutyAsync(DutyInput input, string? ifMatch, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var (provider, membership) = await MyWorkplaceAsync(ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, Duty(provider, membership).Etag);
        if (membership is null)
        {
            provider.IsOnDuty = input.IsOnDuty!.Value;
        }
        else
        {
            membership.IsOnDuty = input.IsOnDuty!.Value;
        }

        await SaveAsync(ct).ConfigureAwait(false);
        return Duty(provider, membership);
    }

    private static DutyStatus Duty(Provider provider, CompanyMember? membership) => membership is null
        ? new DutyStatus("Individual", provider.IsOnDuty) { Etag = Concurrency.ETag(provider.RowVersion) }
        : new DutyStatus("Member", membership.IsOnDuty) { Etag = Concurrency.ETag(membership.RowVersion) };
}
