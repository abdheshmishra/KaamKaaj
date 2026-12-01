using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Files;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Files;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

/// <summary>
/// Settings for approved providers (API_AUTH_CATALOG_PROVIDERS §7): profile, services and rates, areas, weekly hours,
/// days off and duty. Individual workers edit their own provider; company admins edit their company; members manage only
/// their own hours, days off and duty (FR-COM-014). Changes never alter existing bookings. Every change to services,
/// rates, areas or hours also touches the provider row, so two devices editing at once conflict (ETag, §0.4).
/// </summary>
public sealed partial class ProviderSettings(IAppDbContext db, IClock clock, ICurrentUser currentUser, FileService files)
{
    private const int MaxDaysOffRange = 30;

    // ---------- profile ----------

    public async Task<ProviderProfile> ProfileAsync(CancellationToken ct) =>
        await ProfileOfAsync(await MyProviderAsync(ct).ConfigureAwait(false), ct).ConfigureAwait(false);

    public async Task<ProviderProfile> UpdateProfileAsync(ProfileInput input, string? ifMatch, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var provider = await MyProviderAsync(ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, Concurrency.ETag(provider.RowVersion));
        if (input.PhotoUploadId is { } upload)
        {
            provider.ProfilePhotoFileId = (await files.ClaimUploadAsync(upload, FilePurpose.ProfilePhoto, Me, provider.ProfilePhotoFileId,
                "photoUploadId", ct).ConfigureAwait(false)).Id;
        }
        else if (input.RemovePhoto == true)
        {
            provider.ProfilePhotoFileId = null;
        }

        provider.BioEn = Clean(input.BioEn);
        provider.BioNe = Clean(input.BioNe);
        await SaveAsync(ct).ConfigureAwait(false);
        return await ProfileOfAsync(provider, ct).ConfigureAwait(false);
    }

    private async Task<ProviderProfile> ProfileOfAsync(Provider p, CancellationToken ct)
    {
        var badges = await (from b in db.Set<ProviderBadge>().AsNoTracking()
                            join c in db.Set<ServiceCategory>().AsNoTracking() on b.CategoryId equals c.Id into cs
                            from c in cs.DefaultIfEmpty()
                            where b.ProviderId == p.Id && b.RevokedAtUtc == null
                            orderby b.Id
                            select new BadgeItem(b.PublicId, b.Badge, c == null ? null : c.NameEn)).ToListAsync(ct).ConfigureAwait(false);
        var photo = p.ProfilePhotoFileId is { } fid
            ? await db.Set<StoredFile>().AsNoTracking().FirstOrDefaultAsync(f => f.Id == fid && f.ScanStatus == FileScanStatus.Clean, ct).ConfigureAwait(false)
            : null;
        var open = await db.Set<ProviderApplication>().AsNoTracking()
            .Where(a => a.ProviderId == p.Id && (a.Status == ApplicationStatus.Draft || a.Status == ApplicationStatus.Submitted
                                                 || a.Status == ApplicationStatus.UnderReview || a.Status == ApplicationStatus.ChangesRequested))
            .OrderByDescending(a => a.Id).Select(a => new OpenApplicationRef(a.PublicId, a.Type, a.Status)).FirstOrDefaultAsync(ct).ConfigureAwait(false);

        return new ProviderProfile(p.PublicId, p.Type, p.DisplayName, p.Status, photo is null ? null : files.Link(photo), p.BioEn, p.BioNe,
            p.MemberSince, p.RatingAverage, p.RatingCount, p.CompletedJobCount, badges,
            p.Type == ProviderType.Individual ? p.IsOnDuty : null, await BookabilityAsync(p, ct).ConfigureAwait(false), open)
        {
            Etag = Concurrency.ETag(p.RowVersion),
        };
    }

    /// <summary>Why customers can or can't book this provider right now (P-10).</summary>
    private async Task<Bookability> BookabilityAsync(Provider p, CancellationToken ct)
    {
        var reasons = new List<string>();
        if (p.Type == ProviderType.Individual)
        {
            if (!p.IsOnDuty)
            {
                reasons.Add("OffDuty");
            }

            if (await db.Set<WorkerProfile>().AnyAsync(w => w.UserId == p.OwnerUserId && w.IdDocumentChangedPendingReview, ct).ConfigureAwait(false))
            {
                reasons.Add("IdChangePending");
            }
        }

        var offered = await (from ps in db.Set<ProviderService>().AsNoTracking()
                             join s in db.Set<Service>().AsNoTracking() on ps.ServiceId equals s.Id
                             join c in db.Set<ServiceCategory>().AsNoTracking() on s.CategoryId equals c.Id
                             where ps.ProviderId == p.Id && ps.IsActive
                             select new { ps.Rate, ps.RateStatus, s.BookingMode, Open = s.IsActive && c.IsActive }).ToListAsync(ct).ConfigureAwait(false);
        if (!offered.Any(x => x.Open && (x.BookingMode == BookingMode.Quotation || (x.Rate != null && x.RateStatus == RateStatus.Active))))
        {
            reasons.Add("NoActiveRates");
        }

        if (!await (from a in db.Set<ProviderServiceArea>() join w in db.Set<Ward>() on a.WardId equals w.Id
                    where a.ProviderId == p.Id && a.IsActive && w.IsEnabled select a).AnyAsync(ct).ConfigureAwait(false))
        {
            reasons.Add("NoAreas");
        }

        if (!await db.Set<AvailabilityRule>().AnyAsync(r => r.ProviderId == p.Id && r.IsActive, ct).ConfigureAwait(false))
        {
            reasons.Add("NoHours");
        }

        if (await db.Set<User>().AnyAsync(u => u.Id == p.OwnerUserId && (u.Status == UserStatus.Restricted || u.Status == UserStatus.Suspended), ct)
                .ConfigureAwait(false))
        {
            reasons.Add("AccountRestricted");
        }

        return new Bookability(reasons.Count == 0 && p.Status == ProviderStatus.Approved, reasons,
            offered.Count(x => x.RateStatus == RateStatus.OutOfRange));
    }

    // ---------- context ----------

    private long Me => currentUser.UserId ?? throw IdentityErrors.SignInRequired();

    private DateOnly TodayInNepal => DateOnly.FromDateTime(clock.UtcNow.UtcDateTime.AddMinutes(345));

    /// <summary>The caller's provider: their individual provider, or the company they administer (by active role).</summary>
    private async Task<Provider> MyProviderAsync(CancellationToken ct)
    {
        var me = Me;
        var provider = currentUser.Role == nameof(RoleId.CompanyAdmin)
            ? await (from m in db.Set<CompanyMember>()
                     join p in db.Set<Provider>() on m.CompanyProviderId equals p.Id
                     where m.UserId == me && m.Status == MemberStatus.Active && m.MemberRole == MemberRole.CompanyAdmin
                     select p).FirstOrDefaultAsync(ct).ConfigureAwait(false)
            : await db.Set<Provider>().FirstOrDefaultAsync(p => p.OwnerUserId == me && p.Type == ProviderType.Individual, ct).ConfigureAwait(false);
        return provider ?? throw AppException.NotFound();
    }

    /// <summary>The person doing jobs: an individual worker, or a member/admin of a company (their membership).</summary>
    private async Task<(Provider Provider, CompanyMember? Membership)> MyWorkplaceAsync(CancellationToken ct)
    {
        var me = Me;
        if (currentUser.Role == nameof(RoleId.IndividualWorker))
        {
            return (await MyProviderAsync(ct).ConfigureAwait(false), null);
        }

        var membership = await db.Set<CompanyMember>().FirstOrDefaultAsync(m => m.UserId == me && m.Status == MemberStatus.Active, ct).ConfigureAwait(false)
                         ?? throw AppException.NotFound();
        var company = await db.Set<Provider>().FirstAsync(p => p.Id == membership.CompanyProviderId, ct).ConfigureAwait(false);
        return (company, membership);
    }

    /// <summary>Marks the provider changed so its ETag changes with any settings change.</summary>
    private void Touch(Provider p) => db.Entry(p).Property(x => x.DisplayName).IsModified = true;

    private void Touch(CompanyMember m) => db.Entry(m).Property(x => x.IsOnDuty).IsModified = true;

    private async Task SaveAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw Concurrency.Changed();
        }
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static AppException Field(string field, string code, string message = "Please check the highlighted fields.") =>
        new(ErrorKind.BusinessRule, ErrorCodes.ValidationFailed, message, new Dictionary<string, string[]> { [field] = [code] });
}
