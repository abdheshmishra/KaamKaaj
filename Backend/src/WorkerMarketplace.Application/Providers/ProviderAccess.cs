using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

/// <summary>
/// Provider and company facts used by the access rules: approved, not waiting for a new ID document to be reviewed,
/// an active company membership, and assignable to jobs. A suspended provider takes no new work but still finishes
/// the jobs it already has (FR-TRS-008, D-116), so the job steps also let it through; accepting, quoting and
/// answering requests check for Approved themselves.
/// </summary>
public sealed class ProviderAccess(IAppDbContext db) : IProviderAccess
{
    public async Task<bool> IsApprovedProviderAsync(long userId, CancellationToken cancellationToken)
    {
        if (await IsReadyIndividualAsync(userId, false, cancellationToken).ConfigureAwait(false))
        {
            return true;
        }

        // A company admin acting for an approved company.
        return await (from member in db.Set<CompanyMember>()
                      join company in db.Set<Provider>() on member.CompanyProviderId equals company.Id
                      where member.UserId == userId
                            && member.Status == MemberStatus.Active
                            && member.MemberRole == MemberRole.CompanyAdmin
                            && company.Status == ProviderStatus.Approved
                      select member.Id)
            .AnyAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task<bool> HasActiveMembershipAsync(long userId, CancellationToken cancellationToken) =>
        db.Set<CompanyMember>().AnyAsync(m => m.UserId == userId && m.Status == MemberStatus.Active, cancellationToken);

    public async Task<bool> CanDoJobsAsync(long userId, CancellationToken cancellationToken)
    {
        if (await IsReadyIndividualAsync(userId, true, cancellationToken).ConfigureAwait(false))
        {
            return true;
        }

        // Company admins and members: assignable, in an approved (or suspended, for existing jobs) company, with a verified ID not under re-review.
        return await (from member in db.Set<CompanyMember>()
                      join company in db.Set<Provider>() on member.CompanyProviderId equals company.Id
                      join worker in db.Set<WorkerProfile>() on member.UserId equals worker.UserId
                      where member.UserId == userId
                            && member.Status == MemberStatus.Active
                            && member.CanBeAssigned
                            && (company.Status == ProviderStatus.Approved || company.Status == ProviderStatus.Suspended)
                            && worker.IdVerifiedAt != null
                            && !worker.IdChangePendingReview
                      select member.Id)
            .AnyAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>An approved (or, for existing jobs, suspended) individual worker whose ID is not waiting for re-review.</summary>
    private Task<bool> IsReadyIndividualAsync(long userId, bool orSuspended, CancellationToken cancellationToken) =>
        (from provider in db.Set<Provider>()
         join worker in db.Set<WorkerProfile>() on provider.OwnerUserId equals worker.UserId
         where provider.OwnerUserId == userId
               && provider.Type == ProviderType.Individual
               && (provider.Status == ProviderStatus.Approved
                   || (orSuspended && provider.Status == ProviderStatus.Suspended))
               && !worker.IdChangePendingReview
         select provider.Id)
        .AnyAsync(cancellationToken);
}
