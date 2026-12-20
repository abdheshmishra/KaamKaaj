using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Companies.Contracts;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Companies;

/// <summary>The company admin's team screen: who works for the company, open invitations, and removing members.</summary>
public sealed class CompanyTeamService(
    IAppDbContext db,
    IClock clock,
    ICurrentUser currentUser,
    IUserAccessNotifier accessNotifier,
    AuditTrail audit,
    CurrentCompanyLookup companies)
{
    /// <summary>Filters for the team list: <c>Active</c>, <c>PendingKyc</c>, <c>Invited</c>, <c>Deactivated</c>.</summary>
    public static readonly string[] StatusFilters = ["Active", "PendingKyc", "Invited", "Deactivated"];

    private const int MaxInvitationsShown = 100;

    public async Task<CompanyTeam> GetTeamAsync(string? statusFilter, CancellationToken ct)
    {
        var company = await companies.FindMyCompanyAsync(ct).ConfigureAwait(false);
        var members = statusFilter == "Invited"
            ? []
            : await MembersAsync(company, statusFilter, ct).ConfigureAwait(false);
        var invitations = statusFilter is null or "Invited"
            ? await InvitationsAsync(company.Id, ct).ConfigureAwait(false)
            : [];
        return new CompanyTeam(members, invitations);
    }

    /// <summary>
    /// Removes a member (or another company admin) from the company. Their company role is taken away and their
    /// sessions using it are signed out, so access ends at once. Past jobs keep the member's name.
    /// </summary>
    public async Task<MemberItem> DeactivateAsync(Guid memberId, DeactivateMemberRequest request,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var company = await companies.FindMyCompanyAsync(ct).ConfigureAwait(false);
        var member = await FindMemberAsync(company, memberId, ct).ConfigureAwait(false);
        var myUserId = currentUser.RequireUserId();
        EnsureCanBeDeactivated(company, member, myUserId);

        // A member who still holds jobs can't be removed: the admin reassigns or cancels those jobs first (FR-COM-017).
        var jobs = await db.Set<BookingAssignment>().AsNoTracking()
            .Where(a => a.IsActive && a.ProviderId == company.Id && a.MemberUserId == member.UserId)
            .Join(db.Set<Booking>().AsNoTracking(), a => a.BookingId, b => b.Id, (a, b) => b)
            .Where(b => BookingStatuses.HoldingTime.Contains(b.Status))
            .OrderBy(b => b.SlotStart)
            .Select(b => new { b.PublicId, b.BookingNumber })
            .ToListAsync(ct).ConfigureAwait(false);
        if (jobs.Count > 0)
        {
            throw new AppException(ErrorKind.Conflict, CompanyErrors.MemberHasJobs,
                    "This member still has jobs. Reassign or cancel them first.")
                .WithDetail("jobs", jobs.Select(j => new { publicId = j.PublicId, bookingNumber = j.BookingNumber }).ToList());
        }

        var now = clock.UtcNow.UtcDateTime;
        member.Status = MemberStatus.Deactivated;
        member.DeactivatedAt = now;
        member.DeactivatedByUserId = myUserId;
        member.IsOnDuty = false;
        member.CanBeAssigned = false;
        var role = member.MemberRole == MemberRole.CompanyAdmin ? RoleId.CompanyAdmin : RoleId.CompanyMember;
        await db.RevokeRoleAsync(member.UserId, role, "MemberDeactivated", now, ct).ConfigureAwait(false);
        audit.Add("company.member-deactivate", "CompanyMember", member.PublicId.ToString(), myUserId,
            currentUser.Role ?? nameof(RoleId.CompanyAdmin), after: new { Status = nameof(MemberStatus.Deactivated) },
            note: request.Reason!.Trim());
        await db.SaveOrReportConflictAsync(ct).ConfigureAwait(false);

        var userPublicId = await db.Set<User>().Where(u => u.Id == member.UserId).Select(u => u.PublicId)
            .FirstAsync(ct).ConfigureAwait(false);
        accessNotifier.Changed(userPublicId);
        var items = await MembersAsync(company, null, ct, member.Id).ConfigureAwait(false);
        return items.Single();
    }

    private async Task<CompanyMember> FindMemberAsync(Provider company, Guid memberId, CancellationToken ct)
    {
        var member = await db.Set<CompanyMember>()
            .FirstOrDefaultAsync(m => m.PublicId == memberId, ct).ConfigureAwait(false);
        if (member is null)
        {
            throw AppException.NotFound();
        }

        if (member.CompanyProviderId != company.Id)
        {
            throw await companies.DenyOtherCompanyAsync("CompanyMember", memberId, ct).ConfigureAwait(false);
        }

        return member;
    }

    /// <summary>Never the company's owner or the admin themself; a member already removed can't be removed again.</summary>
    private static void EnsureCanBeDeactivated(Provider company, CompanyMember member, long myUserId)
    {
        if (member.UserId == myUserId)
        {
            throw ProviderErrors.Field("memberId", CompanyErrors.CannotDeactivateSelf, "You can't remove yourself.");
        }

        if (member.UserId == company.OwnerUserId)
        {
            throw ProviderErrors.Field("memberId", CompanyErrors.CannotDeactivateOwner,
                "The company's owner can't be removed.");
        }

        if (member.Status != MemberStatus.Active)
        {
            throw new AppException(ErrorKind.Conflict, ProviderErrors.InvalidStateTransition,
                    "This member has already been removed.")
                .WithDetail("currentStatus", member.Status.ToString());
        }
    }

    private async Task<List<MemberItem>> MembersAsync(Provider company, string? statusFilter, CancellationToken ct,
        long? onlyMemberId = null)
    {
        var query = from member in db.Set<CompanyMember>().AsNoTracking()
                    join user in db.Set<User>().AsNoTracking() on member.UserId equals user.Id
                    join worker in db.Set<WorkerProfile>().AsNoTracking() on member.UserId equals worker.UserId
                        into workers
                    from worker in workers.DefaultIfEmpty()
                    where member.CompanyProviderId == company.Id
                    select new { Member = member, User = user, LegalName = worker == null ? null : worker.LegalFullName };
        query = statusFilter switch
        {
            "Active" => query.Where(row => row.Member.Status == MemberStatus.Active),
            "PendingKyc" => query.Where(row => row.Member.Status == MemberStatus.Active && !row.Member.CanBeAssigned),
            "Deactivated" => query.Where(row => row.Member.Status == MemberStatus.Deactivated),
            _ => query,
        };
        if (onlyMemberId is { } id)
        {
            query = query.Where(row => row.Member.Id == id);
        }

        var rows = await query.OrderBy(row => row.Member.Status).ThenBy(row => row.Member.JoinedAt)
            .ToListAsync(ct).ConfigureAwait(false);
        var userIds = rows.Select(row => row.Member.UserId).ToList();
        var kycStatuses = await LatestMemberCheckStatusAsync(company.Id, userIds, ct).ConfigureAwait(false);
        var daysOff = await PeopleOffTodayAsync(company.Id, ct).ConfigureAwait(false);
        var myUserId = currentUser.RequireUserId();
        var jobCounts = await JobCountsAsync(company.Id, userIds, ct).ConfigureAwait(false);

        return rows.Select(row => new MemberItem(
                row.Member.PublicId,
                row.User.PublicId,
                row.User.FullName ?? row.LegalName,
                row.User.PhoneNumber ?? "",
                row.Member.MemberRole,
                row.Member.UserId == company.OwnerUserId,
                row.Member.Status,
                kycStatuses.GetValueOrDefault(row.Member.UserId, "NotStarted"),
                row.Member.CanBeAssigned,
                row.Member.IsOnDuty,
                daysOff.CompanyClosed || daysOff.UserIds.Contains(row.Member.UserId),
                UpcomingJobCount: jobCounts.GetValueOrDefault(row.Member.UserId).Upcoming,
                CompletedJobCount: jobCounts.GetValueOrDefault(row.Member.UserId).Completed,
                RatingAverageOnJobs: null,
                row.Member.JoinedAt,
                row.Member.DeactivatedAt,
                row.Member.UserId == myUserId))
            .ToList();
    }

    /// <summary>
    /// Per member: jobs they hold now (accepted, not finished) and jobs they finished (completed, not taken away from
    /// them by a reassignment).
    /// </summary>
    private async Task<Dictionary<long, (int Upcoming, int Completed)>> JobCountsAsync(long companyId,
        List<long> userIds, CancellationToken ct)
    {
        var rows = await db.Set<BookingAssignment>().AsNoTracking()
            .Where(a => a.ProviderId == companyId && a.MemberUserId != null && userIds.Contains(a.MemberUserId.Value)
                        && (a.IsActive || a.EndReason != AssignmentEndReason.Reassigned))
            .Join(db.Set<Booking>().AsNoTracking(), a => a.BookingId, b => b.Id,
                (a, b) => new { UserId = a.MemberUserId!.Value, a.IsActive, b.Status })
            .Where(x => (x.IsActive && BookingStatuses.HoldingTime.Contains(x.Status)) || x.Status == BookingStatus.Completed)
            .GroupBy(x => x.UserId)
            .Select(g => new
            {
                UserId = g.Key,
                Upcoming = g.Count(x => x.IsActive && x.Status != BookingStatus.Completed),
                Completed = g.Count(x => x.Status == BookingStatus.Completed),
            })
            .ToListAsync(ct).ConfigureAwait(false);
        return rows.ToDictionary(r => r.UserId, r => (r.Upcoming, r.Completed));
    }

    /// <summary>The status of each person's latest ID check for this company ("Draft", "Approved"…).</summary>
    private async Task<Dictionary<long, string>> LatestMemberCheckStatusAsync(long companyId, List<long> userIds,
        CancellationToken ct)
    {
        var applications = await db.Set<ProviderApplication>().AsNoTracking()
            .Where(a => a.Type == ApplicationType.Member
                        && a.CompanyProviderId == companyId
                        && userIds.Contains(a.ApplicantUserId))
            .Select(a => new { a.Id, a.ApplicantUserId, a.Status })
            .ToListAsync(ct).ConfigureAwait(false);
        return applications
            .GroupBy(a => a.ApplicantUserId)
            .ToDictionary(group => group.Key, group => group.MaxBy(a => a.Id)!.Status.ToString());
    }

    /// <summary>Whether the whole company is closed today, and which members have their own day off today.</summary>
    private async Task<(bool CompanyClosed, HashSet<long> UserIds)> PeopleOffTodayAsync(long companyId,
        CancellationToken ct)
    {
        var today = NepalCalendar.Today(clock);
        var rows = await db.Set<DayOff>().AsNoTracking()
            .Where(d => d.ProviderId == companyId && d.IsActive && d.OffDate == today)
            .Select(d => d.MemberUserId)
            .ToListAsync(ct).ConfigureAwait(false);
        return (rows.Contains(null), rows.OfType<long>().ToHashSet());
    }

    private async Task<List<InvitationItem>> InvitationsAsync(long companyId, CancellationToken ct)
    {
        var now = clock.UtcNow.UtcDateTime;
        var rows = await db.Set<CompanyInvitation>().AsNoTracking()
            .Where(i => i.CompanyProviderId == companyId
                        && (i.Status == InvitationStatus.Pending || i.Status == InvitationStatus.Expired))
            .OrderByDescending(i => i.Id)
            .Take(MaxInvitationsShown)
            .ToListAsync(ct).ConfigureAwait(false);
        return rows.Select(invitation => InvitationViews.ItemOf(invitation, now)).ToList();
    }
}
