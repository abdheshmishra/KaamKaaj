using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

/// <summary>Finds applications for the applicant or for staff, and tells whether a round is a re-review.</summary>
public sealed class ApplicationLookup(IAppDbContext db, ICurrentUser currentUser)
{
    /// <summary>The caller's own application. Another person's application looks as if it does not exist.</summary>
    public async Task<ProviderApplication> FindOwnAsync(Guid applicationId, CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        return await db.Set<ProviderApplication>()
                   .FirstOrDefaultAsync(a => a.PublicId == applicationId && a.ApplicantUserId == userId, ct)
                   .ConfigureAwait(false)
               ?? throw AppException.NotFound();
    }

    /// <summary>An application staff can see: anything except a draft that was never submitted.</summary>
    public async Task<ProviderApplication> FindSubmittedAsync(Guid applicationId, CancellationToken ct) =>
        await db.Set<ProviderApplication>()
            .FirstOrDefaultAsync(a => a.PublicId == applicationId && a.Status != ApplicationStatus.Draft, ct)
            .ConfigureAwait(false)
        ?? throw AppException.NotFound();

    /// <summary>
    /// A re-review changes already verified data: an ID change, or a new round for an approved company.
    /// Its values stay in the draft until approved, and the live data stays in use meanwhile.
    /// </summary>
    public async Task<bool> IsReReviewAsync(ProviderApplication application, CancellationToken ct)
    {
        if (application.Type == ApplicationType.IdChange)
        {
            return true;
        }

        return application.Type == ApplicationType.Company
               && application.ProviderId is { } providerId
               && await db.Set<Provider>().AnyAsync(p => p.Id == providerId && p.ApprovedAt != null, ct)
                   .ConfigureAwait(false);
    }
}
