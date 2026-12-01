using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Files;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Application.Providers.Contracts;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Files;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

/// <summary>
/// Saves the sign-up steps, in any order. A first round writes the live rows straight away (they are not public
/// until approval). A re-review round keeps its values in the draft, so the verified data stays in use until staff
/// approve the change.
/// </summary>
public sealed class ApplicationStepsService(
    IAppDbContext db,
    IClock clock,
    ICurrentUser currentUser,
    AuditTrail audit,
    FileService files,
    ApplicationLookup lookup,
    ApplicationSnapshotReader snapshots,
    ApplicationViewBuilder views)
{
    public async Task<ApplicationView> SavePersonalAsync(Guid applicationId, PersonalInput input, string? ifMatch,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var (application, isReReview) = await OpenForEditAsync(applicationId, ApplicationSteps.Personal, ifMatch, ct)
            .ConfigureAwait(false);
        var applicant = await db.Set<User>().AsNoTracking()
            .FirstAsync(u => u.Id == application.ApplicantUserId, ct).ConfigureAwait(false);
        var emergencyPhone = await CheckPersonalAsync(input, applicant, ct).ConfigureAwait(false);

        var provider = application.ProviderId is { } providerId
            ? await db.Set<Provider>().FirstAsync(p => p.Id == providerId, ct).ConfigureAwait(false)
            : null;
        var draft = ApplicationDraft.ReadFrom(application);
        var currentPhotoId = isReReview ? draft.Personal?.PhotoFileId : provider?.ProfilePhotoFileId;
        var photo = await ClaimPhotoAsync(application, input.PhotoUploadId, currentPhotoId, ct).ConfigureAwait(false);

        var values = new DraftPersonal(input.LegalFullName!.Trim(), input.DateOfBirth!.Value, input.Gender, photo?.Id,
            input.AddressText!.Trim(), input.HomeWardId, input.EmergencyContactName!.Trim(), emergencyPhone,
            InputText.TrimOrNull(input.EmergencyContactRelation));
        if (isReReview)
        {
            // Verified identity data changes wait for approval; the live name stays in use until then.
            draft.Personal = values;
            draft.SaveTo(application);
            audit.Add("kyc.personal-change", "ProviderApplication", application.PublicId.ToString(),
                currentUser.RequireUserId(), currentUser.ApplicantRole(), after: new { changed = "personal details" });
        }
        else
        {
            await WriteLivePersonalAsync(application, provider, values, ct).ConfigureAwait(false);
        }

        return await FinishStepAsync(application, ApplicationSteps.Personal, ct).ConfigureAwait(false);
    }

    public async Task<ApplicationView> SaveDocumentsAsync(Guid applicationId, DocumentsInput input, string? ifMatch,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var (application, _) = await OpenForEditAsync(applicationId, ApplicationSteps.Documents, ifMatch, ct)
            .ConfigureAwait(false);
        var districtId = input.IssueDistrictId!.Value;
        if (!await db.Set<District>().AnyAsync(d => d.Id == districtId, ct).ConfigureAwait(false))
        {
            throw ProviderErrors.Field("issueDistrictId", "INVALID_FORMAT");
        }

        var front = await ClaimKycFileAsync(input.FrontUploadId!.Value, "frontUploadId", application, ct)
            .ConfigureAwait(false);
        var back = await ClaimKycFileAsync(input.BackUploadId!.Value, "backUploadId", application, ct)
            .ConfigureAwait(false);
        var selfie = await ClaimKycFileAsync(input.SelfieUploadId!.Value, "selfieUploadId", application, ct)
            .ConfigureAwait(false);

        var isCitizenship = input.IdDocumentKind == "Citizenship";
        var frontType = isCitizenship ? KycDocumentType.CitizenshipFront : KycDocumentType.NationalIdFront;
        var backType = isCitizenship ? KycDocumentType.CitizenshipBack : KycDocumentType.NationalIdBack;
        await ReplaceDocumentsAsync(application, RequiredDocuments.IdentityTypes,
        [
            new NewDocument(frontType, front, input.DocumentNumber!.Trim(), input.IssueDistrictId),
            new NewDocument(backType, back),
            new NewDocument(KycDocumentType.Selfie, selfie),
        ], ct).ConfigureAwait(false);

        // Consent is recorded here. The document number is never logged or audited.
        audit.Add("kyc.documents", "ProviderApplication", application.PublicId.ToString(), currentUser.RequireUserId(),
            currentUser.ApplicantRole(), after: new { kind = input.IdDocumentKind, consentGiven = true });
        return await FinishStepAsync(application, ApplicationSteps.Documents, ct).ConfigureAwait(false);
    }

    public async Task<ApplicationView> SaveServicesAsync(Guid applicationId, ServicesInput input, string? ifMatch,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var (application, isReReview) = await OpenForEditAsync(applicationId, ApplicationSteps.Services, ifMatch, ct)
            .ConfigureAwait(false);
        var serviceIds = input.Services!.Select(s => s.ServiceId!.Value).Distinct().ToList();
        var services = await LoadOpenServicesAsync(serviceIds, ct).ConfigureAwait(false);
        if (application.Type == ApplicationType.Individual && input.ExperienceYears is null)
        {
            throw ProviderErrors.Field("experienceYears", "REQUIRED");
        }

        var evidence = await ClaimEvidenceAsync(application, input.Evidence ?? [], ct).ConfigureAwait(false);
        await ReplaceDocumentsAsync(application, RequiredDocuments.EvidenceTypes, evidence, ct).ConfigureAwait(false);

        var draft = ApplicationDraft.ReadFrom(application);
        // Copied to the worker profile at submit (first round) or at approval.
        draft.ExperienceYears = input.ExperienceYears;
        if (isReReview)
        {
            draft.ServiceIds = serviceIds;
        }
        else
        {
            var internalIds = services.Select(s => s.Service.Id).ToList();
            await ProviderSetupWriter.ReplaceServicesAsync(db, application.ProviderId!.Value, internalIds, ct)
                .ConfigureAwait(false);
        }

        draft.SaveTo(application);
        return await FinishStepAsync(application, ApplicationSteps.Services, ct).ConfigureAwait(false);
    }

    public async Task<ApplicationView> SaveRatesAsync(Guid applicationId, RatesInput input, string? ifMatch,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var (application, isReReview) = await OpenForEditAsync(applicationId, ApplicationSteps.Rates, ifMatch, ct)
            .ConfigureAwait(false);
        var chosenServices = (await snapshots.ReadAsync(application, ct).ConfigureAwait(false)).Services;
        var accepted = CheckRates(input.Rates!, chosenServices);

        if (isReReview)
        {
            var draft = ApplicationDraft.ReadFrom(application);
            draft.Rates ??= [];
            foreach (var (service, rate) in accepted)
            {
                draft.Rates[service.PublicId] = rate;
            }

            draft.SaveTo(application);
        }
        else
        {
            var providerId = application.ProviderId!.Value;
            var rows = await db.Set<ProviderService>()
                .Where(s => s.ProviderId == providerId)
                .ToListAsync(ct).ConfigureAwait(false);
            foreach (var (service, rate) in accepted)
            {
                var row = rows.Single(r => r.ServiceId == service.Id);
                row.Rate = rate;
                row.RateStatus = RateStatus.Active;
            }
        }

        return await FinishStepAsync(application, ApplicationSteps.Rates, ct).ConfigureAwait(false);
    }

    public async Task<ApplicationView> SaveAreasAsync(Guid applicationId, AreasInput input, string? ifMatch,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var (application, isReReview) = await OpenForEditAsync(applicationId, ApplicationSteps.Areas, ifMatch, ct)
            .ConfigureAwait(false);
        // Duplicates are collapsed.
        var wardIds = input.WardIds!.Distinct().ToList();
        await CheckWardsEnabledAsync(wardIds, ct).ConfigureAwait(false);

        if (isReReview)
        {
            var draft = ApplicationDraft.ReadFrom(application);
            draft.WardIds = wardIds.Order().ToList();
            draft.SaveTo(application);
        }
        else
        {
            var providerId = application.ProviderId!.Value;
            var current = await ProviderSetupWriter.LoadAreasAsync(db, providerId, ct).ConfigureAwait(false);
            ProviderSetupWriter.ReplaceAreas(db, providerId, current, wardIds);
        }

        return await FinishStepAsync(application, ApplicationSteps.Areas, ct).ConfigureAwait(false);
    }

    public async Task<ApplicationView> SaveAvailabilityAsync(Guid applicationId, AvailabilityInput input, string? ifMatch,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var (application, isReReview) = await OpenForEditAsync(applicationId, ApplicationSteps.Availability, ifMatch, ct)
            .ConfigureAwait(false);
        var parsed = WeeklyHours.Parse(input.Weekly!, allowEmptyWeek: false);

        if (isReReview)
        {
            var draft = ApplicationDraft.ReadFrom(application);
            draft.Weekly = parsed.Days;
            draft.SaveTo(application);
        }
        else
        {
            await ProviderSetupWriter.ReplaceWeeklyHoursAsync(db, application.ProviderId!.Value, memberUserId: null,
                parsed.Ranges, ct).ConfigureAwait(false);
        }

        return await FinishStepAsync(application, ApplicationSteps.Availability, ct).ConfigureAwait(false);
    }

    public async Task<ApplicationView> SaveCompanyAsync(Guid applicationId, CompanyInput input, string? ifMatch,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var (application, isReReview) = await OpenForEditAsync(applicationId, ApplicationSteps.Company, ifMatch, ct)
            .ConfigureAwait(false);
        var providerId = application.ProviderId!.Value;
        var registrationNo = input.RegistrationNo!.Trim();
        var panVatNo = input.PanVatNo!.Trim();
        await EnsureCompanyNotTakenAsync(providerId, registrationNo, panVatNo, ct).ConfigureAwait(false);
        if (await FindWardAsync(input.OfficeWardId!.Value, ct).ConfigureAwait(false) is null)
        {
            throw ProviderErrors.Field("officeWardId", "AREA_UNKNOWN");
        }

        var provider = await db.Set<Provider>().FirstAsync(p => p.Id == providerId, ct).ConfigureAwait(false);
        var draft = ApplicationDraft.ReadFrom(application);
        var currentLogoId = isReReview ? draft.Company?.LogoFileId : provider.ProfilePhotoFileId;
        var logo = await ClaimLogoAsync(input.LogoUploadId, currentLogoId, ct).ConfigureAwait(false);

        PhoneNumber.TryNormalise(input.ContactPhone, out var contactPhone);
        var values = new DraftCompany(input.LegalName!.Trim(), input.TradeName!.Trim(), registrationNo, panVatNo,
            input.OfficeAddressText!.Trim(), input.OfficeWardId, contactPhone, InputText.TrimOrNull(input.Email),
            input.RepresentativeTitle!.Trim(), logo?.Id);
        if (isReReview)
        {
            // The approved company keeps its live data until this round is approved.
            draft.Company = values;
            draft.SaveTo(application);
        }
        else
        {
            await WriteLiveCompanyAsync(application, provider, values, ct).ConfigureAwait(false);
        }

        audit.Add("kyc.company-details", "ProviderApplication", application.PublicId.ToString(),
            currentUser.RequireUserId(), currentUser.ApplicantRole(),
            after: new { values.LegalName, values.TradeName, values.RegistrationNo });
        try
        {
            return await FinishStepAsync(application, ApplicationSteps.Company, ct).ConfigureAwait(false);
        }
        catch (DbUpdateException ex) when (ex is not DbUpdateConcurrencyException)
        {
            // Another company registered the same numbers at the same moment (unique index).
            throw ProviderErrors.CompanyTaken();
        }
    }

    public async Task<ApplicationView> SaveCompanyDocumentsAsync(Guid applicationId, CompanyDocumentsInput input,
        string? ifMatch, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var (application, _) = await OpenForEditAsync(applicationId, ApplicationSteps.CompanyDocuments, ifMatch, ct)
            .ConfigureAwait(false);
        var registration = await ClaimKycFileAsync(input.RegistrationCertificateUploadId!.Value,
            "registrationCertificateUploadId", application, ct).ConfigureAwait(false);
        var panVat = await ClaimKycFileAsync(input.PanVatCertificateUploadId!.Value,
            "panVatCertificateUploadId", application, ct).ConfigureAwait(false);
        var letter = await ClaimKycFileAsync(input.AuthorityLetterUploadId!.Value,
            "authorityLetterUploadId", application, ct).ConfigureAwait(false);
        await ReplaceDocumentsAsync(application, RequiredDocuments.CompanyTypes,
        [
            new NewDocument(KycDocumentType.CompanyRegistration, registration),
            new NewDocument(KycDocumentType.PanVatCertificate, panVat),
            new NewDocument(KycDocumentType.AuthorityLetter, letter),
        ], ct).ConfigureAwait(false);

        audit.Add("kyc.company-documents", "ProviderApplication", application.PublicId.ToString(),
            currentUser.RequireUserId(), currentUser.ApplicantRole(), after: new { consentGiven = true });
        return await FinishStepAsync(application, ApplicationSteps.CompanyDocuments, ct).ConfigureAwait(false);
    }

    // ---------- checks used by the steps ----------

    /// <summary>
    /// The caller's own application, the step belongs to its kind, it can still be edited, and the ETag matches.
    /// </summary>
    private async Task<(ProviderApplication Application, bool IsReReview)> OpenForEditAsync(Guid applicationId,
        string step, string? ifMatch, CancellationToken ct)
    {
        var application = await lookup.FindOwnAsync(applicationId, ct).ConfigureAwait(false);
        if (!ApplicationSteps.For(application.Type).Contains(step))
        {
            throw ProviderErrors.Field("step", "STEP_NOT_APPLICABLE",
                "This step isn't part of this kind of application.");
        }

        if (application.Status is not (ApplicationStatus.Draft or ApplicationStatus.ChangesRequested))
        {
            throw ProviderErrors.Conflict(ProviderErrors.InvalidStateTransition,
                "This application can't be changed now.");
        }

        Concurrency.Require(ifMatch, Concurrency.ETag(application.RowVersion));
        return (application, await lookup.IsReReviewAsync(application, ct).ConfigureAwait(false));
    }

    /// <summary>
    /// Age 18 or older, a known home ward, and an emergency contact other than the applicant.
    /// Returns the emergency contact's phone number in standard form.
    /// </summary>
    private async Task<string> CheckPersonalAsync(PersonalInput input, User applicant, CancellationToken ct)
    {
        if (NepalCalendar.IsUnder18(input.DateOfBirth!.Value, NepalCalendar.Today(clock)))
        {
            throw ProviderErrors.Field("dateOfBirth", "AGE_UNDER_18", "Providers must be 18 or older.");
        }

        if (await FindWardAsync(input.HomeWardId!.Value, ct).ConfigureAwait(false) is null)
        {
            throw ProviderErrors.Field("homeWardId", "AREA_UNKNOWN");
        }

        PhoneNumber.TryNormalise(input.EmergencyContactPhone, out var emergencyPhone);
        if (emergencyPhone == applicant.PhoneNumber)
        {
            throw ProviderErrors.Field("emergencyContactPhone", "OWN_PHONE",
                "The emergency contact must be someone else.");
        }

        return emergencyPhone;
    }

    /// <summary>Every chosen service, and its category, must be active.</summary>
    private async Task<List<OfferableService>> LoadOpenServicesAsync(List<Guid> serviceIds, CancellationToken ct)
    {
        var services = await OfferableService.LoadAsync(db, serviceIds, ct).ConfigureAwait(false);
        for (var index = 0; index < serviceIds.Count; index++)
        {
            var serviceId = serviceIds[index];
            if (services.FirstOrDefault(s => s.Service.PublicId == serviceId) is not { IsOpen: true })
            {
                throw ProviderErrors.Field($"services[{index}].serviceId", "SERVICE_INACTIVE",
                    "One of these services isn't available.");
            }
        }

        return services;
    }

    /// <summary>
    /// Each rate must be for a chosen fixed-price service and inside its allowed range. The range is read again now,
    /// so a range narrowed after the page was loaded is enforced.
    /// </summary>
    private static List<(Service Service, decimal Rate)> CheckRates(IReadOnlyList<RateInput> rates,
        List<Service> chosenServices)
    {
        var problems = new RateRangeProblems();
        var accepted = new List<(Service Service, decimal Rate)>();
        for (var index = 0; index < rates.Count; index++)
        {
            var entry = rates[index];
            var service = chosenServices.FirstOrDefault(s => s.PublicId == entry.ServiceId)
                          ?? throw ProviderErrors.Field($"rates[{index}].serviceId", "SERVICE_NOT_OFFERED",
                              "Choose this service in the services step first.");
            if (!ServicePricing.IsFixedPrice(service.BookingMode))
            {
                throw ProviderErrors.Field($"rates[{index}].serviceId", "SERVICE_NOT_FIXED_PRICE",
                    "This service is priced by quotation only.");
            }

            if (service.MinPrice is null || ServicePricing.IsOutsideRange(entry.Rate, service))
            {
                problems.Add($"rates[{index}].rate", service);
            }

            accepted.Add((service, entry.Rate!.Value));
        }

        problems.ThrowIfAny();
        return accepted;
    }

    private async Task CheckWardsEnabledAsync(List<int> wardIds, CancellationToken ct)
    {
        var wards = await db.Set<Ward>().AsNoTracking()
            .Where(w => wardIds.Contains(w.Id))
            .ToListAsync(ct).ConfigureAwait(false);
        for (var index = 0; index < wardIds.Count; index++)
        {
            var wardId = wardIds[index];
            var ward = wards.FirstOrDefault(w => w.Id == wardId);
            if (ward is null || !ward.IsEnabled)
            {
                throw ProviderErrors.Field($"wardIds[{index}]", ward is null ? "AREA_UNKNOWN" : "AREA_NOT_ENABLED",
                    "One of these areas isn't available.");
            }
        }
    }

    /// <summary>The registration and PAN/VAT numbers must not belong to another company.</summary>
    private async Task EnsureCompanyNotTakenAsync(long providerId, string registrationNo, string panVatNo,
        CancellationToken ct)
    {
        var taken = await db.Set<CompanyProfile>()
            .AnyAsync(c => c.ProviderId != providerId
                           && (c.RegistrationNo == registrationNo || c.PanVatNo == panVatNo), ct)
            .ConfigureAwait(false);
        if (taken)
        {
            throw ProviderErrors.CompanyTaken();
        }
    }

    private async Task<Ward?> FindWardAsync(int wardId, CancellationToken ct) =>
        await db.Set<Ward>().AsNoTracking().FirstOrDefaultAsync(w => w.Id == wardId, ct).ConfigureAwait(false);

    // ---------- writing ----------

    /// <summary>First round: the worker profile and (for an individual) the provider's photo and public name.</summary>
    private async Task WriteLivePersonalAsync(ProviderApplication application, Provider? provider, DraftPersonal values,
        CancellationToken ct)
    {
        var worker = await db.Set<WorkerProfile>()
            .FirstOrDefaultAsync(w => w.UserId == application.ApplicantUserId, ct).ConfigureAwait(false);
        if (worker is null)
        {
            worker = new WorkerProfile { UserId = application.ApplicantUserId };
            db.Set<WorkerProfile>().Add(worker);
        }

        worker.LegalFullName = values.LegalFullName;
        worker.DateOfBirth = values.DateOfBirth;
        worker.Gender = values.Gender;
        worker.AddressText = values.AddressText;
        worker.HomeWardId = values.HomeWardId;
        worker.EmergencyContactName = values.EmergencyContactName;
        worker.EmergencyContactPhone = values.EmergencyContactPhone;
        worker.EmergencyContactRelation = values.EmergencyContactRelation;
        if (application.Type == ApplicationType.Individual && provider is not null)
        {
            provider.ProfilePhotoFileId = values.PhotoFileId;
            provider.DisplayName = ProviderDisplayName.FromLegalName(values.LegalFullName);
        }
    }

    /// <summary>First round: the company profile and the provider's public name and logo.</summary>
    private async Task WriteLiveCompanyAsync(ProviderApplication application, Provider provider, DraftCompany values,
        CancellationToken ct)
    {
        var profile = await db.Set<CompanyProfile>()
            .FirstOrDefaultAsync(c => c.ProviderId == provider.Id, ct).ConfigureAwait(false);
        if (profile is null)
        {
            profile = new CompanyProfile { ProviderId = provider.Id };
            db.Set<CompanyProfile>().Add(profile);
        }

        profile.LegalName = values.LegalName;
        profile.TradeName = values.TradeName;
        profile.RegistrationNo = values.RegistrationNo;
        profile.PanVatNo = values.PanVatNo;
        profile.OfficeAddressText = values.OfficeAddressText;
        profile.OfficeWardId = values.OfficeWardId;
        profile.ContactPhone = values.ContactPhone;
        profile.Email = values.Email;
        profile.RepresentativeUserId = application.ApplicantUserId;
        profile.RepresentativeTitle = values.RepresentativeTitle;
        provider.DisplayName = values.TradeName;
        provider.ProfilePhotoFileId = values.LogoFileId;
    }

    /// <summary>
    /// Records the step as the current one (which also changes the application's ETag) and saves everything.
    /// </summary>
    private async Task<ApplicationView> FinishStepAsync(ProviderApplication application, string step,
        CancellationToken ct)
    {
        application.CurrentStep = step;
        db.Entry(application).Property(a => a.CurrentStep).IsModified = true;
        await db.SaveOrReportConflictAsync(ct).ConfigureAwait(false);
        return await views.BuildAsync(application, ct).ConfigureAwait(false);
    }

    // ---------- files ----------

    /// <summary>The profile photo is required for an individual worker and optional otherwise.</summary>
    private async Task<StoredFile?> ClaimPhotoAsync(ProviderApplication application, Guid? uploadId, long? currentPhotoId,
        CancellationToken ct)
    {
        if (uploadId is { } photoUploadId)
        {
            return await files.ClaimUploadAsync(photoUploadId, FilePurpose.ProfilePhoto, currentUser.RequireUserId(),
                currentPhotoId, "photoUploadId", ct).ConfigureAwait(false);
        }

        if (application.Type == ApplicationType.Individual)
        {
            throw ProviderErrors.Field("photoUploadId", "REQUIRED", "A profile photo is required.");
        }

        return null;
    }

    private async Task<StoredFile?> ClaimLogoAsync(Guid? uploadId, long? currentLogoId, CancellationToken ct) =>
        uploadId is { } logoUploadId
            ? await files.ClaimUploadAsync(logoUploadId, FilePurpose.ProfilePhoto, currentUser.RequireUserId(),
                currentLogoId, "logoUploadId", ct).ConfigureAwait(false)
            : null;

    private async Task<List<NewDocument>> ClaimEvidenceAsync(ProviderApplication application,
        IReadOnlyList<EvidenceInput> evidence, CancellationToken ct)
    {
        var documents = new List<NewDocument>();
        for (var index = 0; index < evidence.Count; index++)
        {
            var item = evidence[index];
            var file = await ClaimKycFileAsync(item.UploadId!.Value, $"evidence[{index}].uploadId", application, ct)
                .ConfigureAwait(false);
            documents.Add(new NewDocument(Enum.Parse<KycDocumentType>(item.Kind!), file));
        }

        return documents;
    }

    private Task<StoredFile> ClaimKycFileAsync(Guid uploadId, string field, ProviderApplication application,
        CancellationToken ct) =>
        files.ClaimUploadAsync(uploadId, FilePurpose.KycDocument, application.ApplicantUserId,
            alreadyAttachedFileId: null, field, ct);

    /// <summary>
    /// Replaces this round's documents of the given group (identity, company or evidence). Replaced documents are
    /// hidden, not deleted, so they stay as history.
    /// </summary>
    private async Task ReplaceDocumentsAsync(ProviderApplication application, KycDocumentType[] group,
        IEnumerable<NewDocument> documents, CancellationToken ct)
    {
        var old = await db.Set<KycDocument>()
            .Where(d => d.ApplicationId == application.Id && d.IsActive && group.Contains(d.DocumentType))
            .ToListAsync(ct).ConfigureAwait(false);
        foreach (var document in old)
        {
            document.IsActive = false;
        }

        foreach (var document in documents)
        {
            db.Set<KycDocument>().Add(new KycDocument
            {
                ApplicationId = application.Id,
                OwnerUserId = application.ApplicantUserId,
                DocumentType = document.Type,
                FileId = document.File.Id,
                ReviewStatus = KycReviewStatus.Pending,
                DocumentNumber = document.Number,
                IssueDistrictId = document.IssueDistrictId,
            });
        }
    }

    /// <summary>A document file to attach to the application.</summary>
    private sealed record NewDocument(KycDocumentType Type, StoredFile File, string? Number = null,
        short? IssueDistrictId = null);
}
