using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

/// <summary>
/// Real provider/company facts for the access rules (API_CONTRACT §3, D-043): approved and not suspended, not waiting on
/// an ID-document change (UX-27), active company membership, assignable for jobs (UX-19, FR-COM-016).
/// </summary>
public sealed class ProviderAccess(IAppDbContext db) : IProviderAccess
{
    public async Task<bool> IsApprovedProviderAsync(long userId, CancellationToken cancellationToken)
    {
        if (await IndividualReadyAsync(userId, cancellationToken).ConfigureAwait(false))
        {
            return true;
        }

        // A company admin acting for an approved company.
        return await (from m in db.Set<CompanyMember>()
                      join p in db.Set<Provider>() on m.CompanyProviderId equals p.Id
                      where m.UserId == userId && m.Status == MemberStatus.Active && m.MemberRole == MemberRole.CompanyAdmin
                            && p.Status == ProviderStatus.Approved
                      select m.Id).AnyAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task<bool> HasActiveMembershipAsync(long userId, CancellationToken cancellationToken) =>
        db.Set<CompanyMember>().AnyAsync(m => m.UserId == userId && m.Status == MemberStatus.Active, cancellationToken);

    public async Task<bool> CanDoJobsAsync(long userId, CancellationToken cancellationToken)
    {
        if (await IndividualReadyAsync(userId, cancellationToken).ConfigureAwait(false))
        {
            return true;
        }

        // Company admins and members: assignable, in an approved company, with a verified ID not under re-review.
        return await (from m in db.Set<CompanyMember>()
                      join p in db.Set<Provider>() on m.CompanyProviderId equals p.Id
                      join w in db.Set<WorkerProfile>() on m.UserId equals w.UserId
                      where m.UserId == userId && m.Status == MemberStatus.Active && m.CanBeAssigned && p.Status == ProviderStatus.Approved
                            && w.IdVerifiedAtUtc != null && !w.IdDocumentChangedPendingReview
                      select m.Id).AnyAsync(cancellationToken).ConfigureAwait(false);
    }

    private Task<bool> IndividualReadyAsync(long userId, CancellationToken ct) =>
        (from p in db.Set<Provider>()
         join w in db.Set<WorkerProfile>() on p.OwnerUserId equals w.UserId
         where p.OwnerUserId == userId && p.Type == ProviderType.Individual && p.Status == ProviderStatus.Approved
               && !w.IdDocumentChangedPendingReview
         select p.Id).AnyAsync(ct);
}
