using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Files;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

public sealed partial class ProviderApplications
{
    public async Task<ApplicationView> SavePersonalAsync(Guid applicationId, PersonalInput input, string? ifMatch, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var (a, reReview) = await OpenForEditAsync(applicationId, Steps.Personal, ifMatch, ct).ConfigureAwait(false);
        var applicant = await db.Set<User>().AsNoTracking().FirstAsync(u => u.Id == a.ApplicantUserId, ct).ConfigureAwait(false);

        if (input.DateOfBirth!.Value.AddYears(18) > TodayInNepal)
        {
            throw Field("dateOfBirth", "AGE_UNDER_18", "Providers must be 18 or older.");
        }

        if (await WardAsync(input.HomeWardId!.Value, ct).ConfigureAwait(false) is null)
        {
            throw Field("homeWardId", "AREA_UNKNOWN");
        }

        PhoneNumber.TryNormalise(input.EmergencyContactPhone, out var emergencyPhone);
        if (emergencyPhone == applicant.PhoneNumber)
        {
            throw Field("emergencyContactPhone", "OWN_PHONE", "The emergency contact must be someone else.");
        }

        var provider = a.ProviderId is { } pid ? await db.Set<Provider>().FirstAsync(p => p.Id == pid, ct).ConfigureAwait(false) : null;
        var draft = Draft(a);
        long? currentPhoto = reReview ? draft.Personal?.PhotoFileId : provider?.ProfilePhotoFileId;
        StoredFile? photo = null;
        if (input.PhotoUploadId is { } photoUpload)
        {
            photo = await files.ClaimUploadAsync(photoUpload, FilePurpose.ProfilePhoto, Me, currentPhoto, "photoUploadId", ct).ConfigureAwait(false);
        }
        else if (a.Type == ApplicationType.Individual)
        {
            throw Field("photoUploadId", "REQUIRED", "A profile photo is required.");
        }

        var name = input.LegalFullName!.Trim();
        var values = new DraftPersonal(name, input.DateOfBirth.Value, input.Gender, photo?.Id, input.AddressText!.Trim(),
            input.HomeWardId, input.EmergencyContactName!.Trim(), emergencyPhone, Clean(input.EmergencyContactRelation));

        if (reReview)
        {
            // Verified identity data changes wait for approval (T-06); the live name stays in use until then.
            draft.Personal = values;
            SaveDraft(a, draft);
            audit.Add("kyc.personal-change", "ProviderApplication", a.PublicId.ToString(), Me, Actor,
                after: new { changed = "personal details" });
        }
        else
        {
            var worker = await db.Set<WorkerProfile>().FirstOrDefaultAsync(w => w.UserId == a.ApplicantUserId, ct).ConfigureAwait(false);
            if (worker is null)
            {
                worker = new WorkerProfile { UserId = a.ApplicantUserId };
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
            if (a.Type == ApplicationType.Individual && provider is not null)
            {
                provider.ProfilePhotoFileId = photo?.Id;
                provider.DisplayName = PublicName(name); // "Hari T." (D-026)
            }
        }

        return await FinishStepAsync(a, Steps.Personal, ct).ConfigureAwait(false);
    }

    public async Task<ApplicationView> SaveDocumentsAsync(Guid applicationId, DocumentsInput input, string? ifMatch, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var (a, _) = await OpenForEditAsync(applicationId, Steps.Documents, ifMatch, ct).ConfigureAwait(false);
        if (!await db.Set<District>().AnyAsync(d => d.Id == input.IssueDistrictId!.Value, ct).ConfigureAwait(false))
        {
            throw Field("issueDistrictId", "INVALID_FORMAT");
        }

        var front = await ClaimKycAsync(input.FrontUploadId!.Value, "frontUploadId", a, ct).ConfigureAwait(false);
        var back = await ClaimKycAsync(input.BackUploadId!.Value, "backUploadId", a, ct).ConfigureAwait(false);
        var selfie = await ClaimKycAsync(input.SelfieUploadId!.Value, "selfieUploadId", a, ct).ConfigureAwait(false);

        var citizenship = input.IdDocumentKind == "Citizenship";
        await ReplaceDocumentsAsync(a, IdTypes,
        [
            (citizenship ? KycDocumentType.CitizenshipFront : KycDocumentType.NationalIdFront, front, input.DocumentNumber!.Trim(), input.IssueDistrictId),
            (citizenship ? KycDocumentType.CitizenshipBack : KycDocumentType.NationalIdBack, back, null, null),
            (KycDocumentType.Selfie, selfie, null, null),
        ], ct).ConfigureAwait(false);

        // Consent is recorded here (NFR-PRV-001). The document number is never logged or audited.
        audit.Add("kyc.documents", "ProviderApplication", a.PublicId.ToString(), Me, Actor,
            after: new { kind = input.IdDocumentKind, consentGiven = true });
        return await FinishStepAsync(a, Steps.Documents, ct).ConfigureAwait(false);
    }

    public async Task<ApplicationView> SaveServicesAsync(Guid applicationId, ServicesInput input, string? ifMatch, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var (a, reReview) = await OpenForEditAsync(applicationId, Steps.Services, ifMatch, ct).ConfigureAwait(false);
        var ids = input.Services!.Select(s => s.ServiceId!.Value).Distinct().ToList();
        var services = await (from s in db.Set<Service>()
                              join c in db.Set<ServiceCategory>() on s.CategoryId equals c.Id
                              where ids.Contains(s.PublicId)
                              select new { s, CategoryActive = c.IsActive }).ToListAsync(ct).ConfigureAwait(false);
        for (var i = 0; i < ids.Count; i++)
        {
            if (services.FirstOrDefault(x => x.s.PublicId == ids[i]) is not { s.IsActive: true, CategoryActive: true })
            {
                throw Field($"services[{i}].serviceId", "SERVICE_INACTIVE", "One of these services isn't available.");
            }
        }

        if (a.Type == ApplicationType.Individual && input.ExperienceYears is null)
        {
            throw Field("experienceYears", "REQUIRED");
        }

        var evidence = new List<(KycDocumentType, StoredFile, string?, short?)>();
        for (var i = 0; i < (input.Evidence?.Count ?? 0); i++)
        {
            var e = input.Evidence![i];
            var file = await ClaimKycAsync(e.UploadId!.Value, $"evidence[{i}].uploadId", a, ct).ConfigureAwait(false);
            evidence.Add((Enum.Parse<KycDocumentType>(e.Kind!), file, null, null));
        }

        await ReplaceDocumentsAsync(a, EvidenceTypes, evidence, ct).ConfigureAwait(false);

        var draft = Draft(a);
        draft.ExperienceYears = input.ExperienceYears; // copied to the worker profile at submit (first round) or approval
        if (reReview)
        {
            draft.ServiceIds = ids;
        }
        else
        {
            var providerId = a.ProviderId!.Value;
            var existing = await db.Set<ProviderService>().Where(s => s.ProviderId == providerId).ToListAsync(ct).ConfigureAwait(false);
            foreach (var row in existing)
            {
                row.IsActive = services.Any(x => x.s.Id == row.ServiceId); // a removed service keeps its old rate, inactive
            }

            foreach (var x in services.Where(x => existing.All(e => e.ServiceId != x.s.Id)))
            {
                db.Set<ProviderService>().Add(new ProviderService { ProviderId = providerId, ServiceId = x.s.Id, IsActive = true });
            }
        }

        SaveDraft(a, draft);
        return await FinishStepAsync(a, Steps.Services, ct).ConfigureAwait(false);
    }

    public async Task<ApplicationView> SaveRatesAsync(Guid applicationId, RatesInput input, string? ifMatch, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var (a, reReview) = await OpenForEditAsync(applicationId, Steps.Rates, ifMatch, ct).ConfigureAwait(false);
        var selected = (await SnapshotAsync(a, ct).ConfigureAwait(false)).Services;

        var outOfRange = new Dictionary<string, string[]>();
        var allowed = new List<object>();
        var accepted = new List<(Service Service, decimal Rate)>();
        for (var i = 0; i < input.Rates!.Count; i++)
        {
            var entry = input.Rates[i];
            var service = selected.FirstOrDefault(s => s.PublicId == entry.ServiceId);
            if (service is null)
            {
                throw Field($"rates[{i}].serviceId", "SERVICE_NOT_OFFERED", "Choose this service in the services step first.");
            }

            if (!IsFixedPrice(service.BookingMode))
            {
                throw Field($"rates[{i}].serviceId", "SERVICE_NOT_FIXED_PRICE", "This service is priced by quotation only.");
            }

            // The current range is read again now, so a range narrowed after the page loaded is enforced.
            if (entry.Rate < service.MinPrice || entry.Rate > service.MaxPrice || service.MinPrice is null)
            {
                outOfRange[$"rates[{i}].rate"] = [RateOutOfRange];
                allowed.Add(new { serviceId = service.PublicId, minPrice = service.MinPrice, maxPrice = service.MaxPrice });
            }

            accepted.Add((service, entry.Rate!.Value));
        }

        if (outOfRange.Count > 0)
        {
            throw new AppException(ErrorKind.BusinessRule, RateOutOfRange, "A rate is outside the allowed range.", outOfRange)
                .WithDetail("allowedRanges", allowed);
        }

        if (reReview)
        {
            var draft = Draft(a);
            draft.Rates ??= [];
            foreach (var (service, rate) in accepted)
            {
                draft.Rates[service.PublicId] = rate;
            }

            SaveDraft(a, draft);
        }
        else
        {
            var providerId = a.ProviderId!.Value;
            var rows = await db.Set<ProviderService>().Where(s => s.ProviderId == providerId).ToListAsync(ct).ConfigureAwait(false);
            foreach (var (service, rate) in accepted)
            {
                var row = rows.Single(r => r.ServiceId == service.Id);
                row.Rate = rate;
                row.RateStatus = RateStatus.Active;
            }
        }

        return await FinishStepAsync(a, Steps.Rates, ct).ConfigureAwait(false);
    }

    public async Task<ApplicationView> SaveAreasAsync(Guid applicationId, AreasInput input, string? ifMatch, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var (a, reReview) = await OpenForEditAsync(applicationId, Steps.Areas, ifMatch, ct).ConfigureAwait(false);
        var ids = input.WardIds!.Distinct().ToList(); // duplicates are collapsed
        var wards = await db.Set<Ward>().AsNoTracking().Where(w => ids.Contains(w.Id)).ToListAsync(ct).ConfigureAwait(false);
        for (var i = 0; i < ids.Count; i++)
        {
            var ward = wards.FirstOrDefault(w => w.Id == ids[i]);
            if (ward is null || !ward.IsEnabled)
            {
                throw Field($"wardIds[{i}]", ward is null ? "AREA_UNKNOWN" : "AREA_NOT_ENABLED", "One of these areas isn't available.");
            }
        }

        if (reReview)
        {
            var draft = Draft(a);
            draft.WardIds = ids.Order().ToList();
            SaveDraft(a, draft);
        }
        else
        {
            var providerId = a.ProviderId!.Value;
            var current = await db.Set<ProviderServiceArea>().Where(w => w.ProviderId == providerId).ToListAsync(ct).ConfigureAwait(false);
            foreach (var row in current)
            {
                row.IsActive = ids.Contains(row.WardId); // removed wards are hidden, not deleted (D-048)
            }

            foreach (var id in ids.Where(id => current.All(c => c.WardId != id)))
            {
                db.Set<ProviderServiceArea>().Add(new ProviderServiceArea { ProviderId = providerId, WardId = id });
            }
        }

        return await FinishStepAsync(a, Steps.Areas, ct).ConfigureAwait(false);
    }

    public async Task<ApplicationView> SaveAvailabilityAsync(Guid applicationId, AvailabilityInput input, string? ifMatch, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var (a, reReview) = await OpenForEditAsync(applicationId, Steps.Availability, ifMatch, ct).ConfigureAwait(false);
        var days = new List<DayView>();
        var rules = new List<AvailabilityRule>();
        for (var d = 0; d < input.Weekly!.Count; d++)
        {
            var day = input.Weekly[d];
            var ranges = new List<(TimeOnly Start, TimeOnly End)>();
            for (var r = 0; r < (day.Ranges?.Count ?? 0); r++)
            {
                var field = $"weekly[{d}].ranges[{r}]";
                var start = AvailabilityInputValidator.ParseTime(day.Ranges![r].Start);
                var end = AvailabilityInputValidator.ParseTime(day.Ranges[r].End);
                if (start is null || end is null)
                {
                    throw Field(field, "INVALID_FORMAT");
                }

                if (start.Value.Minute % 30 != 0 || end.Value.Minute % 30 != 0)
                {
                    throw Field(field, "TIME_STEP", "Use 30-minute steps (e.g. 09:00, 09:30).");
                }

                if (start >= end)
                {
                    throw Field(field, "END_BEFORE_START");
                }

                if (ranges.Any(x => start < x.End && x.Start < end))
                {
                    throw Field(field, "RANGE_OVERLAP");
                }

                ranges.Add((start.Value, end.Value));
            }

            if (days.Any(x => x.DayOfWeek == day.DayOfWeek))
            {
                throw Field($"weekly[{d}].dayOfWeek", "INVALID_FORMAT", "Each day may appear once.");
            }

            var ordered = ranges.OrderBy(x => x.Start).ToList();
            days.Add(new DayView(day.DayOfWeek!.Value, ordered.Select(x => new RangeView(x.Start.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture), x.End.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture))).ToList()));
            rules.AddRange(ordered.Select(x => new AvailabilityRule
            {
                ProviderId = a.ProviderId ?? 0, DayOfWeek = (byte)day.DayOfWeek.Value, StartLocalTime = x.Start, EndLocalTime = x.End,
            }));
        }

        if (rules.Count == 0)
        {
            throw Field("weekly", "REQUIRED", "Add at least one working period in the week.");
        }

        if (reReview)
        {
            var draft = Draft(a);
            draft.Weekly = days.OrderBy(x => x.DayOfWeek).ToList();
            SaveDraft(a, draft);
        }
        else
        {
            var providerId = a.ProviderId!.Value;
            // Old hours are kept as history, hidden (D-048).
            foreach (var old in await db.Set<AvailabilityRule>()
                         .Where(r => r.ProviderId == providerId && r.MemberUserId == null && r.IsActive).ToListAsync(ct).ConfigureAwait(false))
            {
                old.IsActive = false; // saved together with the new hours
            }
            db.Set<AvailabilityRule>().AddRange(rules);
        }

        return await FinishStepAsync(a, Steps.Availability, ct).ConfigureAwait(false);
    }

    public async Task<ApplicationView> SaveCompanyAsync(Guid applicationId, CompanyInput input, string? ifMatch, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var (a, reReview) = await OpenForEditAsync(applicationId, Steps.Company, ifMatch, ct).ConfigureAwait(false);
        var providerId = a.ProviderId!.Value;
        var registrationNo = input.RegistrationNo!.Trim();
        var pan = input.PanVatNo!.Trim();
        if (await db.Set<CompanyProfile>().AnyAsync(c => c.ProviderId != providerId && (c.RegistrationNo == registrationNo || c.PanVatNo == pan), ct)
                .ConfigureAwait(false))
        {
            // The other company is never named.
            throw Conflict(CompanyAlreadyRegistered, "This company is already registered. Please contact support.");
        }

        if (await WardAsync(input.OfficeWardId!.Value, ct).ConfigureAwait(false) is null)
        {
            throw Field("officeWardId", "AREA_UNKNOWN");
        }

        var provider = await db.Set<Provider>().FirstAsync(p => p.Id == providerId, ct).ConfigureAwait(false);
        var draft = Draft(a);
        StoredFile? logo = null;
        if (input.LogoUploadId is { } logoUpload)
        {
            logo = await files.ClaimUploadAsync(logoUpload, FilePurpose.ProfilePhoto, Me,
                reReview ? draft.Company?.LogoFileId : provider.ProfilePhotoFileId, "logoUploadId", ct).ConfigureAwait(false);
        }

        PhoneNumber.TryNormalise(input.ContactPhone, out var contactPhone);
        var values = new DraftCompany(input.LegalName!.Trim(), input.TradeName!.Trim(), registrationNo, pan, input.OfficeAddressText!.Trim(),
            input.OfficeWardId, contactPhone, Clean(input.Email), input.RepresentativeTitle!.Trim(), logo?.Id);

        if (reReview)
        {
            draft.Company = values; // the approved company keeps its live data until this round is approved (T-06)
            SaveDraft(a, draft);
        }
        else
        {
            var profile = await db.Set<CompanyProfile>().FirstOrDefaultAsync(c => c.ProviderId == providerId, ct).ConfigureAwait(false);
            if (profile is null)
            {
                profile = new CompanyProfile { ProviderId = providerId };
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
            profile.RepresentativeUserId = a.ApplicantUserId;
            profile.RepresentativeTitle = values.RepresentativeTitle;
            provider.DisplayName = values.TradeName;
            provider.ProfilePhotoFileId = logo?.Id;
        }

        audit.Add("kyc.company-details", "ProviderApplication", a.PublicId.ToString(), Me, Actor,
            after: new { values.LegalName, values.TradeName, values.RegistrationNo });
        try
        {
            return await FinishStepAsync(a, Steps.Company, ct).ConfigureAwait(false);
        }
        catch (DbUpdateException ex) when (ex is not DbUpdateConcurrencyException)
        {
            throw Conflict(CompanyAlreadyRegistered, "This company is already registered. Please contact support.");
        }
    }

    public async Task<ApplicationView> SaveCompanyDocumentsAsync(Guid applicationId, CompanyDocumentsInput input, string? ifMatch,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var (a, _) = await OpenForEditAsync(applicationId, Steps.CompanyDocuments, ifMatch, ct).ConfigureAwait(false);
        var registration = await ClaimKycAsync(input.RegistrationCertificateUploadId!.Value, "registrationCertificateUploadId", a, ct).ConfigureAwait(false);
        var pan = await ClaimKycAsync(input.PanVatCertificateUploadId!.Value, "panVatCertificateUploadId", a, ct).ConfigureAwait(false);
        var letter = await ClaimKycAsync(input.AuthorityLetterUploadId!.Value, "authorityLetterUploadId", a, ct).ConfigureAwait(false);
        await ReplaceDocumentsAsync(a, CompanyDocTypes,
        [
            (KycDocumentType.CompanyRegistration, registration, null, null),
            (KycDocumentType.PanVatCertificate, pan, null, null),
            (KycDocumentType.AuthorityLetter, letter, null, null),
        ], ct).ConfigureAwait(false);
        audit.Add("kyc.company-documents", "ProviderApplication", a.PublicId.ToString(), Me, Actor, after: new { consentGiven = true });
        return await FinishStepAsync(a, Steps.CompanyDocuments, ct).ConfigureAwait(false);
    }

    // ---------- step helpers ----------

    private string Actor => currentUser.Role ?? "Applicant";

    /// <summary>Own application, step allowed for its type, still editable, and the ETag matches.</summary>
    private async Task<(ProviderApplication Application, bool ReReview)> OpenForEditAsync(Guid applicationId, string step, string? ifMatch,
        CancellationToken ct)
    {
        var a = await FindOwnAsync(applicationId, ct).ConfigureAwait(false);
        if (!StepsFor(a.Type).Contains(step))
        {
            throw Field("step", "STEP_NOT_APPLICABLE", "This step isn't part of this kind of application.");
        }

        if (a.Status is not (ApplicationStatus.Draft or ApplicationStatus.ChangesRequested))
        {
            throw Conflict(InvalidStateTransition, "This application can't be changed now.");
        }

        Concurrency.Require(ifMatch, Concurrency.ETag(a.RowVersion));
        return (a, await IsReReviewAsync(a, ct).ConfigureAwait(false));
    }

    /// <summary>Records the step as the current one (which also changes the application's ETag) and saves everything.</summary>
    private async Task<ApplicationView> FinishStepAsync(ProviderApplication a, string step, CancellationToken ct)
    {
        a.CurrentStep = step;
        db.Entry(a).Property(x => x.CurrentStep).IsModified = true;
        try
        {
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw Concurrency.Changed();
        }

        return await ViewAsync(a, ct).ConfigureAwait(false);
    }

    private Task<StoredFile> ClaimKycAsync(Guid uploadId, string field, ProviderApplication a, CancellationToken ct) =>
        files.ClaimUploadAsync(uploadId, FilePurpose.KycDocument, a.ApplicantUserId, alreadyAttachedFileId: null, field, ct);

    /// <summary>Replaces this round's documents of the given types (identity, company or evidence set).</summary>
    private async Task ReplaceDocumentsAsync(ProviderApplication a, KycDocumentType[] types,
        IEnumerable<(KycDocumentType Type, StoredFile File, string? Number, short? District)> documents, CancellationToken ct)
    {
        var old = await db.Set<KycDocument>().Where(d => d.ApplicationId == a.Id && d.IsActive && types.Contains(d.DocumentType))
            .ToListAsync(ct).ConfigureAwait(false);
        foreach (var document in old)
        {
            document.IsActive = false; // replaced documents stay as history, hidden (D-048)
        }
        foreach (var (type, file, number, district) in documents)
        {
            db.Set<KycDocument>().Add(new KycDocument
            {
                ApplicationId = a.Id, OwnerUserId = a.ApplicantUserId, DocumentType = type, FileId = file.Id,
                ReviewStatus = KycReviewStatus.Pending, DocumentNumber = number, IssueDistrictId = district,
            });
        }
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
