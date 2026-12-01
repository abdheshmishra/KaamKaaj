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
    CurrentProviderLookup providers)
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
        var badges = await BadgesAsync(provider.Id, ct).ConfigureAwait(false);
        var photo = await CleanPhotoAsync(provider.ProfilePhotoFileId, ct).ConfigureAwait(false);
        var openApplication = await OpenApplicationAsync(provider.Id, ct).ConfigureAwait(false);
        var bookability = await BookabilityAsync(provider, ct).ConfigureAwait(false);

        return new ProviderProfile(provider.PublicId, provider.Type, provider.DisplayName, provider.Status,
            photo is null ? null : files.Link(photo), provider.BioEn, provider.BioNe, provider.MemberSince,
            provider.RatingAverage, provider.RatingCount, provider.CompletedJobCount, badges,
            provider.Type == ProviderType.Individual ? provider.IsOnDuty : null, bookability, openApplication)
        {
            Etag = Concurrency.ETag(provider.RowVersion),
        };
    }

    private Task<List<BadgeItem>> BadgesAsync(long providerId, CancellationToken ct) =>
        (from badge in db.Set<ProviderBadge>().AsNoTracking()
         join category in db.Set<ServiceCategory>().AsNoTracking() on badge.CategoryId equals category.Id into categories
         from category in categories.DefaultIfEmpty()
         where badge.ProviderId == providerId && badge.RevokedAt == null
         orderby badge.Id
         select new BadgeItem(badge.PublicId, badge.Badge, category == null ? null : category.NameEn))
        .ToListAsync(ct);

    /// <summary>The photo file, only once it has passed the virus scan.</summary>
    private async Task<StoredFile?> CleanPhotoAsync(long? fileId, CancellationToken ct) =>
        fileId is { } id
            ? await db.Set<StoredFile>().AsNoTracking()
                .FirstOrDefaultAsync(f => f.Id == id && f.ScanStatus == FileScanStatus.Clean, ct).ConfigureAwait(false)
            : null;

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

    /// <summary>Why customers can or cannot book this provider right now.</summary>
    private async Task<Bookability> BookabilityAsync(Provider provider, CancellationToken ct)
    {
        var reasons = new List<string>();
        if (provider.Type == ProviderType.Individual)
        {
            if (!provider.IsOnDuty)
            {
                reasons.Add("OffDuty");
            }

            if (await HasPendingIdChangeAsync(provider.OwnerUserId, ct).ConfigureAwait(false))
            {
                reasons.Add("IdChangePending");
            }
        }

        var offered = await OfferedServicesAsync(provider.Id, ct).ConfigureAwait(false);
        if (!offered.Any(s => s.IsOpen && (s.BookingMode == BookingMode.Quotation || s.HasActiveRate)))
        {
            reasons.Add("NoActiveRates");
        }

        if (!await HasEnabledAreaAsync(provider.Id, ct).ConfigureAwait(false))
        {
            reasons.Add("NoAreas");
        }

        var hasHours = await db.Set<AvailabilityRule>()
            .AnyAsync(r => r.ProviderId == provider.Id && r.IsActive, ct).ConfigureAwait(false);
        if (!hasHours)
        {
            reasons.Add("NoHours");
        }

        if (await IsAccountLimitedAsync(provider.OwnerUserId, ct).ConfigureAwait(false))
        {
            reasons.Add("AccountRestricted");
        }

        var isBookable = reasons.Count == 0 && provider.Status == ProviderStatus.Approved;
        return new Bookability(isBookable, reasons, offered.Count(s => s.RateStatus == RateStatus.OutOfRange));
    }

    private Task<bool> HasPendingIdChangeAsync(long ownerUserId, CancellationToken ct) =>
        db.Set<WorkerProfile>().AnyAsync(w => w.UserId == ownerUserId && w.IdChangePendingReview, ct);

    private async Task<List<OfferedRate>> OfferedServicesAsync(long providerId, CancellationToken ct)
    {
        var rows = await (from offered in db.Set<ProviderService>().AsNoTracking()
                          join service in db.Set<Service>().AsNoTracking() on offered.ServiceId equals service.Id
                          join category in db.Set<ServiceCategory>().AsNoTracking() on service.CategoryId equals category.Id
                          where offered.ProviderId == providerId && offered.IsActive
                          select new
                          {
                              offered.Rate,
                              offered.RateStatus,
                              service.BookingMode,
                              IsOpen = service.IsActive && category.IsActive,
                          })
            .ToListAsync(ct).ConfigureAwait(false);
        return rows.Select(row => new OfferedRate(row.Rate, row.RateStatus, row.BookingMode, row.IsOpen)).ToList();
    }

    private Task<bool> HasEnabledAreaAsync(long providerId, CancellationToken ct) =>
        (from area in db.Set<ProviderServiceArea>()
         join ward in db.Set<Ward>() on area.WardId equals ward.Id
         where area.ProviderId == providerId && area.IsActive && ward.IsEnabled
         select area)
        .AnyAsync(ct);

    private Task<bool> IsAccountLimitedAsync(long ownerUserId, CancellationToken ct) =>
        db.Set<User>().AnyAsync(u => u.Id == ownerUserId
                                     && (u.Status == UserStatus.Restricted || u.Status == UserStatus.Suspended), ct);

    /// <summary>One offered service, as far as bookability needs it.</summary>
    private sealed record OfferedRate(decimal? Rate, RateStatus RateStatus, BookingMode BookingMode, bool IsOpen)
    {
        public bool HasActiveRate => Rate != null && RateStatus == RateStatus.Active;
    }
}
