using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Companies.Contracts;
using WorkerMarketplace.Application.Files;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Application.Providers.Contracts;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Files;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Companies;

/// <summary>
/// The company admin's view and editing of the company's details. Contact details, address, trade name and logo
/// can be changed at any time; the legal name, registration number and PAN/VAT number need a new review.
/// </summary>
public sealed class CompanyProfileService(
    IAppDbContext db,
    ICurrentUser currentUser,
    FileService files,
    AuditTrail audit,
    CurrentCompanyLookup companies)
{
    public async Task<CompanyProfileView> GetAsync(CancellationToken ct)
    {
        var company = await companies.FindMyCompanyAsync(ct).ConfigureAwait(false);
        var profile = await FindProfileAsync(company, ct).ConfigureAwait(false);
        return await ViewOfAsync(company, profile, ct).ConfigureAwait(false);
    }

    public async Task<CompanyProfileView> UpdateAsync(CompanyProfileInput input, string? ifMatch, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var company = await companies.FindMyCompanyAsync(ct).ConfigureAwait(false);
        var profile = await FindProfileAsync(company, ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, Concurrency.ETag(profile.RowVersion));
        EnsureLegalDetailsUnchanged(profile, input);

        var wardExists = await db.Set<Ward>().AnyAsync(w => w.Id == input.OfficeWardId, ct).ConfigureAwait(false);
        if (!wardExists)
        {
            throw ProviderErrors.Field("officeWardId", "AREA_UNKNOWN");
        }

        await UpdateLogoAsync(company, input, ct).ConfigureAwait(false);
        var before = AuditValues(company, profile);

        PhoneNumber.TryNormalise(input.ContactPhone, out var contactPhone);
        profile.TradeName = input.TradeName!.Trim();
        profile.OfficeAddressText = input.OfficeAddressText!.Trim();
        profile.OfficeWardId = input.OfficeWardId;
        profile.ContactPhone = contactPhone;
        profile.Email = InputText.TrimOrNull(input.Email);
        profile.RepresentativeTitle = input.RepresentativeTitle!.Trim();
        company.DisplayName = profile.TradeName;

        // The ETag comes from the profile row, so mark it changed even when only the logo changed.
        db.Entry(profile).Property(p => p.TradeName).IsModified = true;
        audit.Add("company.profile-update", "Provider", company.PublicId.ToString(), currentUser.RequireUserId(),
            currentUser.Role ?? nameof(RoleId.CompanyAdmin), after: AuditValues(company, profile), before: before);
        await db.SaveOrReportConflictAsync(ct).ConfigureAwait(false);
        return await ViewOfAsync(company, profile, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// The legal details were checked against the registration documents, so a change needs a new review
    /// (the admin starts one; the company stays bookable on its approved details meanwhile). Nothing is saved.
    /// </summary>
    private static void EnsureLegalDetailsUnchanged(CompanyProfile profile, CompanyProfileInput input)
    {
        var unchanged = profile.LegalName == input.LegalName!.Trim()
                        && profile.RegistrationNo == input.RegistrationNo!.Trim()
                        && profile.PanVatNo == input.PanVatNo!.Trim();
        if (!unchanged)
        {
            throw new AppException(ErrorKind.Conflict, CompanyErrors.ReviewRequired,
                "Changing the legal name, registration number or PAN/VAT number needs a new review.");
        }
    }

    private async Task UpdateLogoAsync(Provider company, CompanyProfileInput input, CancellationToken ct)
    {
        if (input.LogoUploadId is { } uploadId)
        {
            var logo = await files.ClaimUploadAsync(uploadId, FilePurpose.ProfilePhoto, currentUser.RequireUserId(),
                company.ProfilePhotoFileId, "logoUploadId", ct).ConfigureAwait(false);
            company.ProfilePhotoFileId = logo.Id;
        }
        else if (input.RemoveLogo == true)
        {
            company.ProfilePhotoFileId = null;
        }
    }

    private async Task<CompanyProfile> FindProfileAsync(Provider company, CancellationToken ct) =>
        await db.Set<CompanyProfile>().FirstOrDefaultAsync(p => p.ProviderId == company.Id, ct).ConfigureAwait(false)
        ?? throw AppException.NotFound();

    private async Task<CompanyProfileView> ViewOfAsync(Provider company, CompanyProfile profile, CancellationToken ct)
    {
        var officeWard = await OfficeWardAsync(profile.OfficeWardId, ct).ConfigureAwait(false);
        var representative = await db.Set<User>().AsNoTracking()
            .Where(u => u.Id == profile.RepresentativeUserId)
            .Select(u => new { u.PublicId, u.FullName })
            .FirstAsync(ct).ConfigureAwait(false);
        var ownerId = await db.Set<User>().AsNoTracking()
            .Where(u => u.Id == company.OwnerUserId)
            .Select(u => u.PublicId)
            .FirstAsync(ct).ConfigureAwait(false);
        var logo = await db.FindCleanFileAsync(company.ProfilePhotoFileId, ct).ConfigureAwait(false);
        var badges = await db.ActiveBadgesAsync(company.Id, ct).ConfigureAwait(false);
        var openReReview = await OpenReReviewAsync(company.Id, ct).ConfigureAwait(false);

        return new CompanyProfileView(company.PublicId, company.Status, profile.LegalName, profile.TradeName,
            profile.RegistrationNo, profile.PanVatNo, profile.OfficeAddressText, officeWard, profile.ContactPhone,
            profile.Email, new RepresentativeView(representative.PublicId, representative.FullName,
                profile.RepresentativeTitle),
            logo is null ? null : files.Link(logo), badges, ownerId, openReReview)
        {
            Etag = Concurrency.ETag(profile.RowVersion),
        };
    }

    private Task<OfficeWardView?> OfficeWardAsync(int? wardId, CancellationToken ct) =>
        (from ward in db.Set<Ward>().AsNoTracking()
         join municipality in db.Set<Municipality>().AsNoTracking() on ward.MunicipalityId equals municipality.Id
         join district in db.Set<District>().AsNoTracking() on municipality.DistrictId equals district.Id
         where ward.Id == wardId
         select new OfficeWardView(ward.Id, ward.WardNo, new NamedRef(municipality.Id, municipality.NameEn),
             new NamedRef(district.Id, district.NameEn), ward.IsEnabled))
        .FirstOrDefaultAsync(ct);

    /// <summary>A new review of the company's details that is still open, if any.</summary>
    private Task<OpenApplicationRef?> OpenReReviewAsync(long companyId, CancellationToken ct) =>
        db.Set<ProviderApplication>().AsNoTracking()
            .Where(a => a.ProviderId == companyId
                        && a.Type == ApplicationType.Company
                        && a.PreviousApplicationId != null
                        && (a.Status == ApplicationStatus.Draft
                            || a.Status == ApplicationStatus.Submitted
                            || a.Status == ApplicationStatus.UnderReview
                            || a.Status == ApplicationStatus.ChangesRequested))
            .OrderByDescending(a => a.Id)
            .Select(a => new OpenApplicationRef(a.PublicId, a.Type, a.Status))
            .FirstOrDefaultAsync(ct);

    private static object AuditValues(Provider company, CompanyProfile profile) => new
    {
        profile.TradeName,
        profile.OfficeAddressText,
        profile.OfficeWardId,
        profile.ContactPhone,
        profile.Email,
        profile.RepresentativeTitle,
        LogoFileId = company.ProfilePhotoFileId,
    };
}
