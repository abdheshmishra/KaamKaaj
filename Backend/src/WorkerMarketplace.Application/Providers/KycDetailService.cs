using System.Globalization;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Application.Providers.Contracts;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Files;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

/// <summary>The full application as a reviewer sees it. Opening it is audited, because it shows personal data.</summary>
public sealed class KycDetailService(
    IAppDbContext db,
    IClock clock,
    ICurrentUser currentUser,
    AuditTrail audit,
    ApplicationLookup lookup,
    ApplicationSnapshotReader snapshots)
{
    public async Task<KycDetail> DetailAsync(Guid applicationId, CancellationToken ct)
    {
        var application = await lookup.FindSubmittedAsync(applicationId, ct).ConfigureAwait(false);
        var detail = await BuildAsync(application, ct).ConfigureAwait(false);
        audit.Add("kyc.view", "ProviderApplication", application.PublicId.ToString(), currentUser.RequireUserId(),
            currentUser.StaffRole());
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return detail;
    }

    private async Task<KycDetail> BuildAsync(ProviderApplication application, CancellationToken ct)
    {
        var snapshot = await snapshots.ReadAsync(application, ct).ConfigureAwait(false);
        var user = await db.Set<User>().AsNoTracking()
            .FirstAsync(u => u.Id == application.ApplicantUserId, ct).ConfigureAwait(false);
        var reviewer = await FindReviewerAsync(application.ReviewedByUserId, ct).ConfigureAwait(false);
        var documents = await DocumentItemsAsync(snapshot.Documents, ct).ConfigureAwait(false);
        var serviceAreas = await ServiceAreaNamesAsync(snapshot.WardIds, ct).ConfigureAwait(false);
        var checks = await ChecksAsync(application.Id, ct).ConfigureAwait(false);
        var skillBadges = await SkillBadgesAsync(snapshot.Provider, ct).ConfigureAwait(false);
        var rereviewDiff = snapshot.IsReReview ? await DiffAsync(application, snapshot, ct).ConfigureAwait(false) : null;
        var services = snapshot.Services
            .Select(s => new KycServiceItem(s.NameEn, snapshot.Rates.TryGetValue(s.Id, out var rate) ? rate.Rate : null,
                s.MinPrice, s.MaxPrice))
            .ToList();

        return new KycDetail(application.PublicId, application.Type, application.Status, reviewer,
            Applicant(snapshot.Personal, user), Company(snapshot.Company), documents,
            RequiredDocuments.MissingFor(application.Type, snapshot.Documents), services, serviceAreas, checks,
            skillBadges, rereviewDiff, History(application), ReviewActions.For(application.Status),
            Concurrency.ETag(application.RowVersion));
    }

    private async Task<PersonRef?> FindReviewerAsync(long? reviewerId, CancellationToken ct) =>
        reviewerId is { } id
            ? await db.Set<User>().AsNoTracking()
                .Where(u => u.Id == id)
                .Select(u => new PersonRef(u.PublicId, u.FullName))
                .FirstOrDefaultAsync(ct).ConfigureAwait(false)
            : null;

    private KycApplicant? Applicant(DraftPersonal? personal, User user)
    {
        if (personal is null)
        {
            return null;
        }

        var age = NepalCalendar.AgeOn(personal.DateOfBirth, NepalCalendar.Today(clock));
        return new KycApplicant(personal.LegalFullName, personal.DateOfBirth, age, age < 18, personal.AddressText,
            PhoneMask.Mask(personal.EmergencyContactPhone), PhoneMask.Mask(user.PhoneNumber),
            user.PhoneVerifiedAt is not null);
    }

    private static KycCompany? Company(DraftCompany? company) =>
        company is null
            ? null
            : new KycCompany(company.LegalName, company.TradeName, company.RegistrationNo, company.PanVatNo,
                company.OfficeAddressText, company.ContactPhone, company.Email, company.RepresentativeTitle);

    /// <summary>The documents of this round whose file still exists.</summary>
    private async Task<List<KycDocumentItem>> DocumentItemsAsync(List<KycDocument> documents, CancellationToken ct)
    {
        var fileIds = documents.Select(d => d.FileId).ToList();
        var filesById = await db.Set<StoredFile>().AsNoTracking()
            .Where(f => fileIds.Contains(f.Id))
            .ToDictionaryAsync(f => f.Id, ct).ConfigureAwait(false);
        return documents
            .Where(d => filesById.ContainsKey(d.FileId))
            .Select(d => new KycDocumentItem(filesById[d.FileId].PublicId, d.DocumentType, filesById[d.FileId].CreatedAt,
                filesById[d.FileId].ContentType, filesById[d.FileId].SizeBytes, d.ReviewStatus))
            .ToList();
    }

    /// <summary>Wards as "Municipality, Ward N".</summary>
    private async Task<List<string>> ServiceAreaNamesAsync(List<int> wardIds, CancellationToken ct)
    {
        var wards = await (from ward in db.Set<Ward>().AsNoTracking()
                           join municipality in db.Set<Municipality>().AsNoTracking()
                               on ward.MunicipalityId equals municipality.Id
                           where wardIds.Contains(ward.Id)
                           select new { municipality.NameEn, ward.WardNo })
            .ToListAsync(ct).ConfigureAwait(false);
        return wards.Select(w => $"{w.NameEn}, Ward {w.WardNo}").ToList();
    }

    private Task<List<KycCheckItem>> ChecksAsync(long applicationId, CancellationToken ct) =>
        (from check in db.Set<ApplicationCheck>().AsNoTracking()
         join checker in db.Set<User>().AsNoTracking() on check.CheckedByUserId equals checker.Id
         where check.ApplicationId == applicationId
         orderby check.Id
         select new KycCheckItem(check.CheckCode, check.Passed, checker.FullName, check.CheckedAt, check.Note))
        .ToListAsync(ct);

    /// <summary>Categories in which the provider already holds the "Skill checked" label.</summary>
    private async Task<List<string>> SkillBadgesAsync(Provider? provider, CancellationToken ct)
    {
        if (provider is null)
        {
            return [];
        }

        return await (from badge in db.Set<ProviderBadge>().AsNoTracking()
                      join category in db.Set<ServiceCategory>().AsNoTracking() on badge.CategoryId equals category.Id
                      where badge.ProviderId == provider.Id
                            && badge.Badge == BadgeType.SkillChecked
                            && badge.RevokedAt == null
                      select category.NameEn)
            .ToListAsync(ct).ConfigureAwait(false);
    }

    /// <summary>What a re-review round would change compared with the live, verified data.</summary>
    private async Task<List<DiffItem>> DiffAsync(ProviderApplication application, ApplicationSnapshot snapshot,
        CancellationToken ct)
    {
        var diff = new List<DiffItem>();
        var draft = ApplicationDraft.ReadFrom(application);
        if (draft.Personal is { } newPersonal)
        {
            var liveWorker = await db.Set<WorkerProfile>().AsNoTracking()
                .FirstOrDefaultAsync(w => w.UserId == application.ApplicantUserId, ct).ConfigureAwait(false);
            if (liveWorker is not null)
            {
                AddIfChanged(diff, "legalFullName", liveWorker.LegalFullName, newPersonal.LegalFullName);
                AddIfChanged(diff, "dateOfBirth", DateText(liveWorker.DateOfBirth), DateText(newPersonal.DateOfBirth));
                AddIfChanged(diff, "addressText", liveWorker.AddressText, newPersonal.AddressText);
            }
        }

        if (draft.Company is { } newCompany && snapshot.Provider is { } provider)
        {
            var liveCompany = await db.Set<CompanyProfile>().AsNoTracking()
                .FirstOrDefaultAsync(c => c.ProviderId == provider.Id, ct).ConfigureAwait(false);
            if (liveCompany is not null)
            {
                AddIfChanged(diff, "legalName", liveCompany.LegalName, newCompany.LegalName);
                AddIfChanged(diff, "tradeName", liveCompany.TradeName, newCompany.TradeName);
                AddIfChanged(diff, "registrationNo", liveCompany.RegistrationNo, newCompany.RegistrationNo);
                AddIfChanged(diff, "panVatNo", liveCompany.PanVatNo, newCompany.PanVatNo);
                AddIfChanged(diff, "officeAddressText", liveCompany.OfficeAddressText, newCompany.OfficeAddressText);
            }
        }

        if (snapshot.Documents.Any(d => RequiredDocuments.IdentityTypes.Contains(d.DocumentType)))
        {
            diff.Add(new DiffItem("idDocuments", "verified documents", "new documents uploaded"));
        }

        return diff;
    }

    private static void AddIfChanged(List<DiffItem> diff, string field, string? from, string? to)
    {
        if (!string.Equals(from, to, StringComparison.Ordinal))
        {
            diff.Add(new DiffItem(field, from, to));
        }
    }

    private static string DateText(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static List<HistoryEntry> History(ProviderApplication application)
    {
        var history = new List<HistoryEntry>();
        if (application.SubmittedAt is { } submitted)
        {
            history.Add(new HistoryEntry("Submitted", submitted));
        }

        if (application.ReviewStartedAt is { } started)
        {
            history.Add(new HistoryEntry("UnderReview", started));
        }

        var decided = application.Status is ApplicationStatus.Approved or ApplicationStatus.Rejected
            or ApplicationStatus.ChangesRequested;
        if (application.ReviewedAt is { } reviewed && decided)
        {
            history.Add(new HistoryEntry(application.Status.ToString(), reviewed));
        }

        return history;
    }
}
