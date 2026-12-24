using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Discovery;

/// <summary>
/// Finds the providers a customer may book for a service in a ward, and loads their calendars so the caller can
/// check any time slot. The rules:
/// <list type="bullet">
/// <item>approved provider whose owner's account is active (suspended or restricted owners are hidden);</item>
/// <item>offers the service with an active rate inside the allowed range (for quotes, a rate is not needed), and covers
/// the (enabled) ward;</item>
/// <item>an individual is on duty and is not waiting for an ID change to be checked;</item>
/// <item>a company has at least one member who can take jobs (see <see cref="ProviderCalendar.IsFreeAt"/>).</item>
/// <item>times already booked are not free (see <see cref="ProviderCalendar.Booked"/>).</item>
/// </list>
/// The service and ward themselves are checked by the caller first.
/// </summary>
public sealed class EligibleProviderFinder(IAppDbContext db, IClock clock, BrowseRosterCache rosters)
{
    /// <summary>
    /// The providers that can take the job. With forQuotes the price comes from a quote, so no rate is needed.
    /// </summary>
    internal async Task<List<ProviderCalendar>> FindAsync(Service service, int wardId, DateOnly fromDate,
        DateOnly toDate, long? onlyProviderId, CancellationToken ct, bool forQuotes = false)
    {
        var candidates = await CandidatesAsync(service.Id, wardId, onlyProviderId, forQuotes, ct)
            .ConfigureAwait(false);
        return await CalendarsOfAsync(candidates, fromDate, toDate, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// The same as <see cref="FindAsync"/>, for looking around only (search, the free times of a service, one
    /// provider's free times): who offers the service, their hours and days off may be up to
    /// <see cref="DiscoveryOptions.BrowseCacheSeconds"/> old (D-127). Bookings are always read fresh. Booking,
    /// accepting and quoting must use <see cref="FindAsync"/>.
    /// </summary>
    internal async Task<List<ProviderCalendar>> FindForBrowsingAsync(Service service, int wardId, DateOnly fromDate,
        DateOnly toDate, long? onlyProviderId, CancellationToken ct)
    {
        var roster = rosters.Find(service.Id, wardId, fromDate, toDate);
        if (roster is null)
        {
            var candidates = await CandidatesAsync(service.Id, wardId, null, forQuotes: false, ct).ConfigureAwait(false);
            // Days off for the whole booking window, so the same roster serves every day customers can pick.
            var today = NepalCalendar.Today(clock);
            var from = fromDate < today ? fromDate : today;
            var lastDay = today.AddDays(31);
            var to = toDate > lastDay ? toDate : lastDay;
            roster = await RosterAsync(candidates, from, to, ct).ConfigureAwait(false);
            rosters.Keep(service.Id, wardId, roster);
        }

        var wanted = onlyProviderId is { } id ? roster.Candidates.Where(c => c.Id == id).ToList() : roster.Candidates;
        var booked = await BookedTimesAsync(wanted.Select(c => c.Id).ToList(), fromDate, toDate, ct)
            .ConfigureAwait(false);
        return Build(wanted, roster, booked);
    }

    /// <summary>
    /// One provider's calendar for one day, whatever services and areas it offers now. Used for jobs already
    /// accepted, e.g. when a company admin picks a member.
    /// </summary>
    internal async Task<ProviderCalendar> CalendarOfAsync(Provider provider, DateOnly day, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(provider);
        var candidate = new CandidateProvider(provider.Id, provider.PublicId, provider.Type, provider.DisplayName,
            provider.ProfilePhotoFileId, provider.RatingAverage, provider.RatingCount, provider.CompletedJobCount,
            provider.MemberSince, Rate: 0);
        var calendars = await CalendarsOfAsync([candidate], day, day, ct).ConfigureAwait(false);
        return calendars[0];
    }

    private async Task<List<ProviderCalendar>> CalendarsOfAsync(List<CandidateProvider> candidates,
        DateOnly fromDate, DateOnly toDate, CancellationToken ct)
    {
        var roster = await RosterAsync(candidates, fromDate, toDate, ct).ConfigureAwait(false);
        var booked = await BookedTimesAsync(candidates.Select(c => c.Id).ToList(), fromDate, toDate, ct)
            .ConfigureAwait(false);
        return Build(candidates, roster, booked);
    }

    /// <summary>Weekly hours, days off and members who can take jobs, grouped once per provider.</summary>
    private async Task<ProviderRoster> RosterAsync(List<CandidateProvider> candidates, DateOnly fromDate,
        DateOnly toDate, CancellationToken ct)
    {
        var providerIds = candidates.Select(c => c.Id).ToList();
        var hours = await db.Set<AvailabilityRule>().AsNoTracking()
            .Where(r => providerIds.Contains(r.ProviderId) && r.IsActive)
            .ToListAsync(ct).ConfigureAwait(false);
        var daysOff = await db.Set<DayOff>().AsNoTracking()
            .Where(d => providerIds.Contains(d.ProviderId) && d.IsActive
                        && d.OffDate >= fromDate && d.OffDate <= toDate)
            .Select(d => new { d.ProviderId, d.MemberUserId, d.OffDate })
            .ToListAsync(ct).ConfigureAwait(false);
        var companyIds = candidates.Where(c => c.Type == ProviderType.Company).Select(c => c.Id).ToList();
        var members = await AssignableMembersAsync(companyIds, ct).ConfigureAwait(false);

        // Grouped once (not searched again for every provider): a ward can have hundreds of providers (D-127).
        return new ProviderRoster(
            candidates,
            hours.ToLookup(r => (r.ProviderId, r.MemberUserId)),
            daysOff.ToLookup(d => (d.ProviderId, d.MemberUserId), d => d.OffDate),
            members.ToLookup(m => m.CompanyId, m => m.UserId),
            fromDate,
            toDate);
    }

    private static List<ProviderCalendar> Build(IReadOnlyList<CandidateProvider> candidates, ProviderRoster roster,
        List<(long ProviderId, BookedTime Time)> booked)
    {
        var bookedOf = booked.ToLookup(b => b.ProviderId, b => b.Time);
        return candidates.Select(candidate => new ProviderCalendar
            {
                Provider = candidate,
                Hours = roster.Hours[(candidate.Id, null)].ToList(),
                DaysOff = roster.DaysOff[(candidate.Id, null)].ToHashSet(),
                Members = roster.MembersOf[candidate.Id]
                    .Select(userId => new MemberCalendar(
                        userId,
                        roster.Hours[(candidate.Id, userId)].ToList(),
                        roster.DaysOff[(candidate.Id, userId)].ToHashSet()))
                    .ToList(),
                Booked = bookedOf[candidate.Id].ToList(),
            })
            .ToList();
    }

    /// <summary>
    /// Requests waiting for an answer and accepted jobs in the date range (with a day either side, for jobs that
    /// cross midnight), each with the member assigned to it, if any.
    /// </summary>
    private async Task<List<(long ProviderId, BookedTime Time)>> BookedTimesAsync(List<long> providerIds,
        DateOnly fromDate, DateOnly toDate, CancellationToken ct)
    {
        var windowStart = NepalCalendar.StartOfDayUtc(fromDate.AddDays(-1));
        var windowEnd = NepalCalendar.StartOfDayUtc(toDate.AddDays(2));
        var statuses = BookingStatuses.HoldingTime.Append(BookingStatus.Requested).ToList();
        var rows = await (from booking in db.Set<Booking>().AsNoTracking()
                          join assignment in db.Set<BookingAssignment>().AsNoTracking().Where(a => a.IsActive)
                              on booking.Id equals assignment.BookingId into assignments
                          from assignment in assignments.DefaultIfEmpty()
                          where providerIds.Contains(booking.ProviderId)
                                // A fixed list written into the SQL: as a parameter, SQL Server unpacked it again
                                // for every booking row (62 ms of processor time per search at pilot size, D-127).
                                && EF.Constant(statuses).Contains(booking.Status)
                                && booking.SlotStart < windowEnd
                                && booking.SlotEnd > windowStart
                          select new
                          {
                              booking.ProviderId, booking.Id, booking.SlotStart, booking.SlotEnd, booking.Status,
                              MemberUserId = assignment == null ? null : assignment.MemberUserId,
                          })
            .ToListAsync(ct).ConfigureAwait(false);
        return rows.Select(r => (r.ProviderId,
                new BookedTime(r.Id, new TimeSlot(r.SlotStart, r.SlotEnd), r.Status, r.MemberUserId)))
            .ToList();
    }

    private Task<List<CandidateProvider>> CandidatesAsync(int serviceId, int wardId, long? onlyProviderId,
        bool forQuotes, CancellationToken ct)
    {
        var query = from provider in db.Set<Provider>().AsNoTracking()
                    join owner in db.Set<User>().AsNoTracking() on provider.OwnerUserId equals owner.Id
                    join offered in db.Set<ProviderService>().AsNoTracking() on provider.Id equals offered.ProviderId
                    join area in db.Set<ProviderServiceArea>().AsNoTracking() on provider.Id equals area.ProviderId
                    join worker in db.Set<WorkerProfile>().AsNoTracking() on provider.OwnerUserId equals worker.UserId
                        into workers
                    from worker in workers.DefaultIfEmpty()
                    where provider.Status == ProviderStatus.Approved
                          && owner.Status == UserStatus.Active
                          && offered.ServiceId == serviceId
                          && offered.IsActive
                          && offered.RateStatus == RateStatus.Active
                          && (forQuotes || offered.Rate != null)
                          && area.WardId == wardId
                          && area.IsActive
                          && (provider.Type == ProviderType.Company
                              || (provider.IsOnDuty && worker != null && !worker.IdChangePendingReview))
                    select new { provider, offered.Rate };
        if (onlyProviderId is { } id)
        {
            query = query.Where(row => row.provider.Id == id);
        }

        return query
            .Select(row => new CandidateProvider(row.provider.Id, row.provider.PublicId, row.provider.Type,
                row.provider.DisplayName, row.provider.ProfilePhotoFileId, row.provider.RatingAverage,
                row.provider.RatingCount, row.provider.CompletedJobCount, row.provider.MemberSince, row.Rate ?? 0))
            .ToListAsync(ct);
    }

    /// <summary>Members who can take jobs: active, on duty, assignable, account active, ID checked and not changing.</summary>
    private async Task<List<(long CompanyId, long UserId)>> AssignableMembersAsync(List<long> companyIds,
        CancellationToken ct)
    {
        var rows = await (from member in db.Set<CompanyMember>().AsNoTracking()
                          join user in db.Set<User>().AsNoTracking() on member.UserId equals user.Id
                          join worker in db.Set<WorkerProfile>().AsNoTracking() on member.UserId equals worker.UserId
                          where companyIds.Contains(member.CompanyProviderId)
                                && member.Status == MemberStatus.Active
                                && member.CanBeAssigned
                                && member.IsOnDuty
                                && user.Status == UserStatus.Active
                                && worker.IdVerifiedAt != null
                                && !worker.IdChangePendingReview
                          select new { member.CompanyProviderId, member.UserId })
            .ToListAsync(ct).ConfigureAwait(false);
        return rows.Select(row => (row.CompanyProviderId, row.UserId)).ToList();
    }
}
