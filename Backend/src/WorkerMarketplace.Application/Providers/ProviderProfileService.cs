using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Files;
using WorkerMarketplace.Application.Providers.Contracts;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Files;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

/// <summary>
/// An approved provider's own profile: photo, bios, labels, and why customers can or cannot book them now.
/// </summary>
public sealed class ProviderProfileService(
    IAppDbContext db,
    ICurrentUser currentUser,
    FileService files,
    CurrentProviderLookup providers,
    ProviderBookability bookabilityCheck)
{
    public async Task<ProviderProfile> GetProfileAsync(CancellationToken ct)
    {
        var provider = await providers.FindMyProviderAsync(ct).ConfigureAwait(false);
        return await ProfileOfAsync(provider, ct).ConfigureAwait(false);
    }

    public async Task<ProviderProfile> UpdateProfileAsync(ProfileInput input, string? ifMatch, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var provider = await providers.FindMyProviderAsync(ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, Concurrency.ETag(provider.RowVersion));
        if (input.PhotoUploadId is { } uploadId)
        {
            var photo = await files.ClaimUploadAsync(uploadId, FilePurpose.ProfilePhoto, currentUser.RequireUserId(),
                provider.ProfilePhotoFileId, "photoUploadId", ct).ConfigureAwait(false);
            provider.ProfilePhotoFileId = photo.Id;
        }
        else if (input.RemovePhoto == true)
        {
            provider.ProfilePhotoFileId = null;
        }

        provider.BioEn = InputText.TrimOrNull(input.BioEn);
        provider.BioNe = InputText.TrimOrNull(input.BioNe);
        await db.SaveOrReportConflictAsync(ct).ConfigureAwait(false);
        return await ProfileOfAsync(provider, ct).ConfigureAwait(false);
    }

    private async Task<ProviderProfile> ProfileOfAsync(Provider provider, CancellationToken ct)
    {
        var badges = await db.ActiveBadgesAsync(provider.Id, ct).ConfigureAwait(false);
        var photo = await db.FindCleanFileAsync(provider.ProfilePhotoFileId, ct).ConfigureAwait(false);
        var openApplication = await OpenApplicationAsync(provider.Id, ct).ConfigureAwait(false);
        var bookability = await bookabilityCheck.CheckAsync(provider, ct).ConfigureAwait(false);

        return new ProviderProfile(provider.PublicId, provider.Type, provider.DisplayName, provider.Status,
            photo is null ? null : files.Link(photo), provider.BioEn, provider.BioNe, provider.MemberSince,
            provider.RatingAverage, provider.RatingCount, provider.CompletedJobCount, badges,
            provider.Type == ProviderType.Individual ? provider.IsOnDuty : null, bookability, openApplication)
        {
            Etag = Concurrency.ETag(provider.RowVersion),
        };
    }

    /// <summary>The newest application of this provider that is still open (for example an ID change).</summary>
    private Task<OpenApplicationRef?> OpenApplicationAsync(long providerId, CancellationToken ct) =>
        db.Set<ProviderApplication>().AsNoTracking()
            .Where(a => a.ProviderId == providerId
                        && (a.Status == ApplicationStatus.Draft
                            || a.Status == ApplicationStatus.Submitted
                            || a.Status == ApplicationStatus.UnderReview
                            || a.Status == ApplicationStatus.ChangesRequested))
            .OrderByDescending(a => a.Id)
            .Select(a => new OpenApplicationRef(a.PublicId, a.Type, a.Status))
            .FirstOrDefaultAsync(ct);
}
