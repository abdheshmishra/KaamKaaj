using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

/// <summary>Finds the provider (and company membership) the signed-in user is acting for.</summary>
public sealed class CurrentProviderLookup(IAppDbContext db, ICurrentUser currentUser)
{
    /// <summary>
    /// The provider the caller manages: their own individual provider, or, when acting as company admin, the
    /// company they administer.
    /// </summary>
    public async Task<Provider> FindMyProviderAsync(CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        var provider = currentUser.Role == nameof(RoleId.CompanyAdmin)
            ? await FindAdministeredCompanyAsync(userId, ct).ConfigureAwait(false)
            : await db.Set<Provider>()
                .FirstOrDefaultAsync(p => p.OwnerUserId == userId && p.Type == ProviderType.Individual, ct)
                .ConfigureAwait(false);
        return provider ?? throw AppException.NotFound();
    }

    /// <summary>
    /// Where the caller does jobs: their individual provider (no membership), or the company they belong to with
    /// their active membership (company admins and members).
    /// </summary>
    public async Task<(Provider Provider, CompanyMember? Membership)> FindMyWorkplaceAsync(CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        if (currentUser.Role == nameof(RoleId.IndividualWorker))
        {
            return (await FindMyProviderAsync(ct).ConfigureAwait(false), null);
        }

        var membership = await db.Set<CompanyMember>()
                             .FirstOrDefaultAsync(m => m.UserId == userId && m.Status == MemberStatus.Active, ct)
                             .ConfigureAwait(false)
                         ?? throw AppException.NotFound();
        var company = await db.Set<Provider>()
            .FirstAsync(p => p.Id == membership.CompanyProviderId, ct).ConfigureAwait(false);
        return (company, membership);
    }

    private Task<Provider?> FindAdministeredCompanyAsync(long userId, CancellationToken ct) =>
        (from member in db.Set<CompanyMember>()
         join company in db.Set<Provider>() on member.CompanyProviderId equals company.Id
         where member.UserId == userId
               && member.Status == MemberStatus.Active
               && member.MemberRole == MemberRole.CompanyAdmin
         select company).FirstOrDefaultAsync(ct);
}
