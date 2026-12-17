using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Files;
using WorkerMarketplace.Tests.Identity;

namespace WorkerMarketplace.Tests.Providers;

/// <summary>
/// Provider sign-up end to end on the real SQL Server. Each test is one rolled-back transaction with its own sample
/// wards and services.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class ApplicationFlowTests : IDisposable
{
    private const string Terms = "draft-1";
    private const string ApplicationsUrl = "/api/v1/provider-applications";
    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public ApplicationFlowTests()
    {
        _factory = new AuthApiFactory(DatabaseFactAttribute.ConnectionString ?? "Data Source=(none)");
        _client = _factory.CreateHttpsClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    // ---------- starting ----------

    [DatabaseFact]
    public async Task Customer_starts_an_individual_application_as_a_draft()
    {
        var user = await Customer();

        var started = await Start(user, "Individual");

        Assert.Equal(HttpStatusCode.Created, started.StatusCode);
        var body = await Json(started);
        var steps = body.GetProperty("steps");
        Assert.Equal("Draft", body.GetProperty("status").GetString());
        Assert.Equal(Terms, body.GetProperty("providerAgreementVersion").GetString()); // What submit must accept (D-079).
        Assert.Equal(6, steps.GetArrayLength());
        Assert.All(steps.EnumerateArray(), step => Assert.Equal("Missing", step.GetProperty("state").GetString()));
        await _factory.WithDbAsync(async db =>
        {
            var hasWorkerRole = await db.Set<UserRole>()
                .AnyAsync(role => role.UserId == user.UserId && role.RoleId == RoleId.IndividualWorker);
            var provider = await db.Set<Provider>().SingleAsync(p => p.OwnerUserId == user.UserId);
            Assert.True(hasWorkerRole);
            Assert.Equal(ProviderStatus.Draft, provider.Status);
        });
    }

    [DatabaseFact]
    public async Task Second_application_is_refused_while_the_first_is_still_open()
    {
        var user = await Customer();
        var first = await Start(user, "Individual");
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var again = await Start(user, "Individual");
        var mine = await Json(await _client.SendAsync(user, HttpMethod.Get, ApplicationsUrl + "/me"));

        Assert.Equal("APPLICATION_ALREADY_OPEN", await ErrorCode(again));
        Assert.Single(mine.GetProperty("items").EnumerateArray());
    }

    [DatabaseFact]
    public async Task Company_owner_cannot_also_apply_as_an_individual()
    {
        var companyOwner = await Customer();
        var companyStart = await Start(companyOwner, "Company");
        Assert.Equal(HttpStatusCode.Created, companyStart.StatusCode);

        var individualStart = await Start(companyOwner, "Individual");

        Assert.Equal("PROVIDER_IDENTITY_CONFLICT", await ErrorCode(individualStart));
    }

    [DatabaseFact]
    public async Task Customer_without_a_provider_cannot_apply_as_a_member_or_for_an_id_change()
    {
        var customer = await Customer();

        var memberStart = await Start(customer, "Member");
        var idChangeStart = await Start(customer, "IdChange");

        Assert.Equal("PROVIDER_IDENTITY_CONFLICT", await ErrorCode(memberStart));
        Assert.Equal("PROVIDER_IDENTITY_CONFLICT", await ErrorCode(idChangeStart));
    }

    [DatabaseFact]
    public async Task Starting_without_an_application_type_is_rejected()
    {
        var customer = await Customer();

        var response = await _client.SendAsync(customer, HttpMethod.Post, ApplicationsUrl,
            new { type = (string?)null }, idempotencyKey: true);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [DatabaseFact]
    public async Task Rejected_applicant_can_reapply_only_after_the_waiting_period()
    {
        var user = await Customer();
        var first = await Json(await Start(user, "Individual"));
        var firstId = first.GetProperty("applicationId").GetGuid();
        await _factory.WithDbAsync(async db =>
        {
            var application = await db.Set<ProviderApplication>().SingleAsync(a => a.PublicId == firstId);
            application.Status = ApplicationStatus.Rejected;
            application.DecisionNote = "Documents did not match.";
            var provider = await db.Set<Provider>().SingleAsync(p => p.Id == application.ProviderId);
            provider.Status = ProviderStatus.Rejected;
            provider.ReapplyAllowedAfter = _factory.Clock.UtcNow.UtcDateTime.AddDays(20);
            await db.SaveChangesAsync();
        });

        var tooSoon = await Json(await Start(user, "Individual"));

        Assert.Equal("REAPPLY_NOT_YET_ALLOWED", tooSoon.GetProperty("code").GetString());
        Assert.True(tooSoon.TryGetProperty("reapplyAllowedFromUtc", out _));

        _factory.Clock.Advance(TimeSpan.FromDays(21));
        var later = await Start(user, "Individual");

        Assert.Equal(HttpStatusCode.Created, later.StatusCode);
        Assert.Equal(firstId, (await Json(later)).GetProperty("previousApplicationId").GetGuid());
    }

    [DatabaseFact]
    public async Task Retried_start_with_the_same_key_creates_one_application()
    {
        var user = await Customer();
        var headers = new Dictionary<string, string> { ["Idempotency-Key"] = Guid.NewGuid().ToString() };
        var body = new { type = "Individual" };

        var firstTry = await _client.SendAsync(user, HttpMethod.Post, ApplicationsUrl, body, headers: headers);
        var retry = await _client.SendAsync(user, HttpMethod.Post, ApplicationsUrl, body, headers: headers);

        var firstId = (await Json(firstTry)).GetProperty("applicationId").GetGuid();
        var retryId = (await Json(retry)).GetProperty("applicationId").GetGuid();
        Assert.Equal(firstId, retryId);
        await _factory.WithDbAsync(async db =>
        {
            var count = await db.Set<ProviderApplication>().CountAsync(a => a.ApplicantUserId == user.UserId);
            Assert.Equal(1, count);
        });
    }

    // ---------- the individual journey ----------

    [DatabaseFact]
    public async Task Individual_worker_completes_every_step_and_submits()
    {
        var data = await ProviderTestData.CreateAsync(_factory);
        var user = await Customer();
        var application = await Json(await Start(user, "Individual"));
        var id = application.GetProperty("applicationId").GetGuid();
        var etag = application.GetProperty("_etag").GetString();

        // Submitting too early lists what is missing.
        var early = await Json(await Submit(user, id));
        Assert.Equal("APPLICATION_INCOMPLETE", early.GetProperty("code").GetString());
        Assert.Equal("MISSING", early.GetProperty("errors").GetProperty("rates")[0].GetString());

        // Personal details: 18 or older, emergency contact is not your own phone, display name is "Hari T.".
        var photo = await UploadAsync(user, TestImages.JpegWithGps(), "ProfilePhoto");
        var personal = new
        {
            legalFullName = "Hari Prasad Thapa",
            dateOfBirth = FormatDate(Today().AddYears(-30)),
            gender = "Male",
            photoUploadId = photo,
            addressText = "Kupondole, near the bridge",
            homeWardId = data.EnabledWard,
            emergencyContactName = "Sita Thapa",
            emergencyContactPhone = "9851098765",
            emergencyContactRelation = "Wife",
        };
        var underage = personal with { dateOfBirth = FormatDate(Today().AddYears(-17)) };
        Assert.Equal("AGE_UNDER_18", await FieldCode(await Put(user, id, "personal", underage, etag)));
        var ownPhone = await _factory.WithDbValueAsync(db =>
            db.Set<User>().Where(u => u.Id == user.UserId).Select(u => u.PhoneNumber!).SingleAsync());
        var ownPhoneAsContact = personal with { emergencyContactPhone = ownPhone[4..] };
        Assert.Equal("OWN_PHONE", await FieldCode(await Put(user, id, "personal", ownPhoneAsContact, etag)));
        etag = await StepOk(user, id, "personal", personal, etag);
        await _factory.WithDbAsync(async db =>
        {
            var provider = await db.Set<Provider>().SingleAsync(p => p.OwnerUserId == user.UserId);
            Assert.Equal("Hari T.", provider.DisplayName);
        });

        // A stale or missing ETag is refused.
        var staleEtag = await Put(user, id, "personal", personal, "AAAAAAAAAAA=");
        var noEtag = await Put(user, id, "personal", personal, null);
        Assert.Equal(HttpStatusCode.PreconditionFailed, staleEtag.StatusCode);
        Assert.Equal((HttpStatusCode)428, noEtag.StatusCode);

        // ID documents: uploads made for another purpose, unknown districts and missing consent are refused.
        var front = await UploadAsync(user, TestImages.JpegWithGps(), "KycDocument");
        var back = await UploadAsync(user, TestImages.Pdf(), "KycDocument");
        var selfie = await UploadAsync(user, TestImages.PngWithMetadata(), "KycDocument");
        var bookingPhoto = await UploadAsync(user, TestImages.JpegWithGps(), "BookingPhoto");
        var documents = new
        {
            idDocumentKind = "Citizenship",
            frontUploadId = front,
            backUploadId = back,
            selfieUploadId = selfie,
            documentNumber = "27-01-76-04512",
            issueDistrictId = data.DistrictId,
            consentGiven = true,
        };
        var wrongPurpose = documents with { backUploadId = bookingPhoto };
        Assert.Equal("UPLOAD_INVALID", await FieldCode(await Put(user, id, "documents", wrongPurpose, etag)));
        var unknownDistrict = await Put(user, id, "documents", documents with { issueDistrictId = (short)32000 }, etag);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, unknownDistrict.StatusCode);
        var noConsent = await Put(user, id, "documents", documents with { consentGiven = false }, etag);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, noConsent.StatusCode);
        etag = await StepOk(user, id, "documents", documents, etag);

        // Services, then rates within the admin's range.
        var inactiveService = new
        {
            services = new[] { new { serviceId = data.InactiveService } },
            experienceYears = 8,
        };
        Assert.Equal("SERVICE_INACTIVE", await FieldCode(await Put(user, id, "services", inactiveService, etag)));
        var services = new
        {
            services = new[] { new { serviceId = data.FixedService }, new { serviceId = data.QuotationService } },
            experienceYears = 8,
        };
        etag = await StepOk(user, id, "services", services, etag);
        var tooHighRate = new { rates = new[] { new { serviceId = data.FixedService, rate = 950 } } };
        var outOfRange = await Json(await Put(user, id, "rates", tooHighRate, etag));
        Assert.Equal("RATE_OUT_OF_RANGE", outOfRange.GetProperty("code").GetString());
        Assert.Equal(900, outOfRange.GetProperty("allowedRanges")[0].GetProperty("maxPrice").GetDecimal());
        var rateForQuotation = new { rates = new[] { new { serviceId = data.QuotationService, rate = 500 } } };
        Assert.Equal("SERVICE_NOT_FIXED_PRICE", await FieldCode(await Put(user, id, "rates", rateForQuotation, etag)));
        var rates = new { rates = new[] { new { serviceId = data.FixedService, rate = 650 } } };
        etag = await StepOk(user, id, "rates", rates, etag);

        // Areas: only enabled wards; a ward listed twice is saved once.
        var withDisabledWard = new { wardIds = new[] { data.EnabledWard, data.DisabledWard } };
        Assert.Equal("AREA_NOT_ENABLED", await FieldCode(await Put(user, id, "areas", withDisabledWard, etag)));
        var areas = new { wardIds = new[] { data.EnabledWard, data.SecondWard, data.EnabledWard } };
        etag = await StepOk(user, id, "areas", areas, etag);

        // Weekly hours: 30-minute steps, start before end, no overlaps.
        var offStep = await Put(user, id, "availability", Week("09:15", "13:00"), etag);
        Assert.Equal("TIME_STEP", await FieldCode(offStep));
        var endBeforeStart = await Put(user, id, "availability", Week("13:00", "09:00"), etag);
        Assert.Equal("END_BEFORE_START", await FieldCode(endBeforeStart));
        var overlapping = new
        {
            weekly = new[]
            {
                new
                {
                    dayOfWeek = 0,
                    ranges = new[] { new { start = "09:00", end = "13:00" }, new { start = "12:00", end = "14:00" } },
                },
            },
        };
        Assert.Equal("RANGE_OVERLAP", await FieldCode(await Put(user, id, "availability", overlapping, etag)));
        var allStepsDone = await Put(user, id, "availability", Week("09:00", "13:00"), etag);
        Assert.Equal(HttpStatusCode.OK, allStepsDone.StatusCode);
        var finalSteps = (await Json(allStepsDone)).GetProperty("steps").EnumerateArray();
        Assert.All(finalSteps, step => Assert.Equal("Complete", step.GetProperty("state").GetString()));

        // Submit: only the current agreement version is accepted; after that the application is locked.
        var outdatedTerms = await Submit(user, id, "old-version");
        Assert.Equal("TERMS_VERSION_OUTDATED", await ErrorCode(outdatedTerms));
        var submitted = await Submit(user, id);
        var submittedBody = await Json(submitted);
        Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        Assert.Equal("Submitted", submittedBody.GetProperty("status").GetString());
        var submittedAgain = await Submit(user, id);
        Assert.Equal("INVALID_STATE_TRANSITION", await ErrorCode(submittedAgain));
        var editAfterSubmit = await Put(user, id, "areas", new { wardIds = new[] { data.EnabledWard } },
            submittedBody.GetProperty("_etag").GetString());
        Assert.Equal("INVALID_STATE_TRANSITION", await ErrorCode(editAfterSubmit));

        await _factory.WithDbAsync(async db =>
        {
            var provider = await db.Set<Provider>().SingleAsync(p => p.OwnerUserId == user.UserId);
            var profile = await db.Set<WorkerProfile>().SingleAsync(worker => worker.UserId == user.UserId);
            var acceptedAgreement = await db.Set<TermsAcceptance>().AnyAsync(terms =>
                terms.UserId == user.UserId && terms.DocumentType == TermsDocumentType.ProviderAgreement);
            var areaCount = await db.Set<ProviderServiceArea>()
                .CountAsync(area => area.WardId == data.EnabledWard || area.WardId == data.SecondWard);
            Assert.Equal(ProviderStatus.Submitted, provider.Status);
            Assert.Equal((byte)8, profile.ExperienceYears);
            Assert.True(acceptedAgreement);
            Assert.Equal(2, areaCount);
        });

        // The document number never reaches the logs.
        Assert.DoesNotContain(_factory.Logs.Lines, line => line.Contains("27-01-76-04512", StringComparison.Ordinal));
    }

    [DatabaseFact]
    public async Task Other_peoples_applications_look_like_they_dont_exist()
    {
        var owner = await Customer();
        var id = (await Json(await Start(owner, "Individual"))).GetProperty("applicationId").GetGuid();
        var stranger = await Customer();
        var staff = await TestAccounts.StaffAsync(_factory, "kyc.review");

        var strangerView = await _client.SendAsync(stranger, HttpMethod.Get, $"{ApplicationsUrl}/{id}");
        var strangerEdit = await Put(stranger, id, "areas", new { wardIds = new[] { 1 } }, "AAAAAAAAAAA=");
        var staffOwnList = await _client.SendAsync(staff, HttpMethod.Get, ApplicationsUrl + "/me");

        Assert.Equal(HttpStatusCode.NotFound, strangerView.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, strangerEdit.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, staffOwnList.StatusCode);
    }

    // ---------- companies ----------

    [DatabaseFact]
    public async Task Company_application_saves_company_details_and_documents()
    {
        var data = await ProviderTestData.CreateAsync(_factory);
        var owner = await Customer();
        var application = await Json(await Start(owner, "Company"));
        var id = application.GetProperty("applicationId").GetGuid();
        var etag = application.GetProperty("_etag").GetString();

        // A company has no personal step.
        var personal = new
        {
            legalFullName = "X Y",
            dateOfBirth = "1990-01-01",
            addressText = "x",
            homeWardId = data.EnabledWard,
            emergencyContactName = "Z",
            emergencyContactPhone = "9851098765",
        };
        Assert.Equal("STEP_NOT_APPLICABLE", await FieldCode(await Put(owner, id, "personal", personal, etag)));

        // Company details: a badly formed PAN is refused; saving makes the owner the company admin.
        var company = new
        {
            legalName = "Sparkle Cleaning Services Pvt. Ltd.",
            tradeName = "Sparkle Cleaners",
            registrationNo = "REG-" + Guid.NewGuid().ToString("N")[..8],
            panVatNo = "6" + Random.Shared.Next(10_000_000, 99_999_999),
            officeAddressText = "Pulchowk",
            officeWardId = data.EnabledWard,
            contactPhone = "9801234567",
            email = "office@example.com",
            representativeTitle = "Managing Director",
        };
        var badPan = await Put(owner, id, "company", company with { panVatNo = "12AB" }, etag);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badPan.StatusCode);
        etag = await StepOk(owner, id, "company", company, etag);
        await _factory.WithDbAsync(async db =>
        {
            var provider = await db.Set<Provider>()
                .SingleAsync(p => p.OwnerUserId == owner.UserId && p.Type == ProviderType.Company);
            var isAdminMember = await db.Set<CompanyMember>().AnyAsync(member =>
                member.UserId == owner.UserId && member.MemberRole == MemberRole.CompanyAdmin && !member.CanBeAssigned);
            var hasAdminRole = await db.Set<UserRole>()
                .AnyAsync(role => role.UserId == owner.UserId && role.RoleId == RoleId.CompanyAdmin);
            Assert.Equal("Sparkle Cleaners", provider.DisplayName);
            Assert.True(isAdminMember);
            Assert.True(hasAdminRole);
        });

        // Another company with the same PAN number is refused without naming the first one.
        var rival = await Customer();
        var rivalApplication = await Json(await Start(rival, "Company"));
        var rivalCompany = company with { registrationNo = "OTHER-" + Guid.NewGuid().ToString("N")[..6] };
        var clash = await Json(await Put(rival, rivalApplication.GetProperty("applicationId").GetGuid(), "company",
            rivalCompany, rivalApplication.GetProperty("_etag").GetString()));
        Assert.Equal("COMPANY_ALREADY_REGISTERED", clash.GetProperty("code").GetString());
        Assert.DoesNotContain("Sparkle", clash.GetRawText(), StringComparison.Ordinal);

        // Company documents complete the company steps.
        var companyDocuments = new
        {
            registrationCertificateUploadId = await UploadAsync(owner, TestImages.Pdf(), "KycDocument"),
            panVatCertificateUploadId = await UploadAsync(owner, TestImages.Pdf(), "KycDocument"),
            authorityLetterUploadId = await UploadAsync(owner, TestImages.JpegWithGps(), "KycDocument"),
            consentGiven = true,
        };
        var saved = await Json(await Put(owner, id, "company-documents", companyDocuments, etag));
        var stepStates = saved.GetProperty("steps").EnumerateArray().ToDictionary(
            step => step.GetProperty("step").GetString()!,
            step => step.GetProperty("state").GetString());
        Assert.Equal("Complete", stepStates["company"]);
        Assert.Equal("Complete", stepStates["company-documents"]);
    }

    // ---------- re-review and resubmission ----------

    [DatabaseFact]
    public async Task Id_change_keeps_the_verified_name_until_approval()
    {
        var data = await ProviderTestData.CreateAsync(_factory);
        var user = await Customer();
        await _factory.WithDbAsync(async db =>
        {
            db.Add(new WorkerProfile
            {
                UserId = user.UserId,
                LegalFullName = "Hari Prasad Thapa",
                DateOfBirth = new DateOnly(1990, 1, 1),
                AddressText = "Kupondole",
                HomeWardId = data.EnabledWard,
                EmergencyContactName = "Sita",
                EmergencyContactPhone = "+9779851098765",
                IdVerifiedAt = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
        });
        var application = await Json(await Start(user, "IdChange"));
        var newPersonal = new
        {
            legalFullName = "Hari Prasad Thapa Magar",
            dateOfBirth = "1990-01-01",
            addressText = "Kupondole",
            homeWardId = data.EnabledWard,
            emergencyContactName = "Sita",
            emergencyContactPhone = "9851098765",
        };

        var saved = await Json(await Put(user, application.GetProperty("applicationId").GetGuid(), "personal",
            newPersonal, application.GetProperty("_etag").GetString()));

        Assert.True(application.GetProperty("isReReview").GetBoolean());
        var savedName = saved.GetProperty("data").GetProperty("personal").GetProperty("legalFullName").GetString();
        Assert.Equal("Hari Prasad Thapa Magar", savedName);
        await _factory.WithDbAsync(async db =>
        {
            var profile = await db.Set<WorkerProfile>().SingleAsync(worker => worker.UserId == user.UserId);
            Assert.Equal("Hari Prasad Thapa", profile.LegalFullName);
        });
    }

    [DatabaseFact]
    public async Task Resubmitting_after_changes_requested_creates_a_linked_round()
    {
        var data = await ProviderTestData.CreateAsync(_factory);
        var user = await Customer();
        var (id, _) = await CompleteIndividualAsync(user, data);
        Assert.Equal(HttpStatusCode.OK, (await Submit(user, id)).StatusCode);
        await _factory.WithDbAsync(async db =>
        {
            var application = await db.Set<ProviderApplication>().SingleAsync(a => a.PublicId == id);
            application.Status = ApplicationStatus.ChangesRequested;
            application.DecisionNote = "Back side is blurred.";
            application.ReviewedAt = DateTime.UtcNow;
            var back = await db.Set<KycDocument>().SingleAsync(document =>
                document.ApplicationId == application.Id && document.DocumentType == KycDocumentType.CitizenshipBack);
            back.ReviewStatus = KycReviewStatus.Rejected;
            await db.SaveChangesAsync();
        });

        // The applicant sees the reviewer's note and which step to fix.
        var view = await Json(await _client.SendAsync(user, HttpMethod.Get, $"{ApplicationsUrl}/{id}"));
        var documentsStep = view.GetProperty("steps").EnumerateArray()
            .Single(step => step.GetProperty("step").GetString() == "documents");
        Assert.Equal("Back side is blurred.", view.GetProperty("decision").GetProperty("note").GetString());
        Assert.Equal("ChangesRequested", documentsStep.GetProperty("state").GetString());

        // New documents are saved and the application is sent again.
        var documents = new
        {
            idDocumentKind = "Citizenship",
            frontUploadId = await UploadAsync(user, TestImages.JpegWithGps(), "KycDocument"),
            backUploadId = await UploadAsync(user, TestImages.JpegWithGps(), "KycDocument"),
            selfieUploadId = await UploadAsync(user, TestImages.JpegWithGps(), "KycDocument"),
            documentNumber = "27-01-76-04512",
            issueDistrictId = data.DistrictId,
            consentGiven = true,
        };
        var documentsSaved = await Put(user, id, "documents", documents, view.GetProperty("_etag").GetString());
        Assert.Equal(HttpStatusCode.OK, documentsSaved.StatusCode);

        var resubmitted = await Json(await Submit(user, id));

        Assert.NotEqual(id, resubmitted.GetProperty("applicationId").GetGuid());
        Assert.Equal(id, resubmitted.GetProperty("previousApplicationId").GetGuid());
        Assert.Equal("Submitted", resubmitted.GetProperty("status").GetString());
        Assert.Equal("ChangesRequested", resubmitted.GetProperty("history")[0].GetProperty("status").GetString());
    }

    [DatabaseFact]
    public async Task Changes_hide_old_areas_hours_and_documents_instead_of_deleting()
    {
        var data = await ProviderTestData.CreateAsync(_factory);
        var user = await Customer();
        var (id, etag) = await CompleteIndividualAsync(user, data);
        var newDocuments = new
        {
            idDocumentKind = "NationalId",
            frontUploadId = await UploadAsync(user, TestImages.JpegWithGps(), "KycDocument"),
            backUploadId = await UploadAsync(user, TestImages.JpegWithGps(), "KycDocument"),
            selfieUploadId = await UploadAsync(user, TestImages.JpegWithGps(), "KycDocument"),
            documentNumber = "NID-123",
            issueDistrictId = data.DistrictId,
            consentGiven = true,
        };

        etag = await StepOk(user, id, "areas", new { wardIds = new[] { data.SecondWard } }, etag);
        etag = await StepOk(user, id, "availability", Week("08:00", "12:00"), etag);
        var view = await Json(await Put(user, id, "documents", newDocuments, etag));

        // The application shows only the current values...
        var current = view.GetProperty("data");
        var wardIds = current.GetProperty("wardIds").EnumerateArray().Select(ward => ward.GetInt32());
        var firstRange = current.GetProperty("weekly")[0].GetProperty("ranges")[0];
        Assert.Equal([data.SecondWard], wardIds);
        Assert.Equal("08:00", firstRange.GetProperty("start").GetString());
        Assert.Equal(3, current.GetProperty("documents").GetArrayLength());

        // ...while the old rows are still in the database, hidden (IsActive = 0).
        await _factory.WithDbAsync(async db =>
        {
            var provider = await db.Set<Provider>().SingleAsync(p => p.OwnerUserId == user.UserId);
            var application = await db.Set<ProviderApplication>().SingleAsync(a => a.PublicId == id);
            var oldArea = await db.Set<ProviderServiceArea>()
                .SingleAsync(area => area.ProviderId == provider.Id && area.WardId == data.EnabledWard);
            var hiddenHours = await db.Set<AvailabilityRule>()
                .CountAsync(rule => rule.ProviderId == provider.Id && !rule.IsActive);
            var hiddenDocuments = await db.Set<KycDocument>()
                .CountAsync(document => document.ApplicationId == application.Id && !document.IsActive);
            var activeDocuments = await db.Set<KycDocument>()
                .CountAsync(document => document.ApplicationId == application.Id && document.IsActive);
            Assert.False(oldArea.IsActive);
            Assert.Equal(1, hiddenHours);
            Assert.Equal(3, hiddenDocuments);
            Assert.Equal(3, activeDocuments);
        });

        // Adding a ward back re-uses (re-shows) its old row.
        var bothWards = new { wardIds = new[] { data.EnabledWard, data.SecondWard } };
        await StepOk(user, id, "areas", bothWards, view.GetProperty("_etag").GetString());

        await _factory.WithDbAsync(async db =>
        {
            var area = await db.Set<ProviderServiceArea>().SingleAsync(a => a.WardId == data.EnabledWard);
            Assert.True(area.IsActive);
        });
    }

    // ---------- helpers ----------

    private async Task<(Guid Id, string Etag)> CompleteIndividualAsync(TestAccount user, ProviderTestData data)
    {
        var application = await Json(await Start(user, "Individual"));
        var id = application.GetProperty("applicationId").GetGuid();
        var etag = application.GetProperty("_etag").GetString()!;
        var personal = new
        {
            legalFullName = "Ram Bahadur Karki",
            dateOfBirth = "1990-05-05",
            photoUploadId = await UploadAsync(user, TestImages.JpegWithGps(), "ProfilePhoto"),
            addressText = "Baneshwor",
            homeWardId = data.EnabledWard,
            emergencyContactName = "Gita",
            emergencyContactPhone = "9851000000",
        };
        etag = await StepOk(user, id, "personal", personal, etag);
        var documents = new
        {
            idDocumentKind = "Citizenship",
            frontUploadId = await UploadAsync(user, TestImages.JpegWithGps(), "KycDocument"),
            backUploadId = await UploadAsync(user, TestImages.JpegWithGps(), "KycDocument"),
            selfieUploadId = await UploadAsync(user, TestImages.JpegWithGps(), "KycDocument"),
            documentNumber = "11-22-33",
            issueDistrictId = data.DistrictId,
            consentGiven = true,
        };
        etag = await StepOk(user, id, "documents", documents, etag);
        var services = new { services = new[] { new { serviceId = data.FixedService } }, experienceYears = 3 };
        etag = await StepOk(user, id, "services", services, etag);
        var rates = new { rates = new[] { new { serviceId = data.FixedService, rate = 500 } } };
        etag = await StepOk(user, id, "rates", rates, etag);
        etag = await StepOk(user, id, "areas", new { wardIds = new[] { data.EnabledWard } }, etag);
        etag = await StepOk(user, id, "availability", Week("10:00", "16:00"), etag);
        return (id, etag);
    }

    /// <summary>Sunday with one time range, Saturday with none.</summary>
    private static object Week(string start, string end) => new
    {
        weekly = new[]
        {
            new { dayOfWeek = 0, ranges = new object[] { new { start, end } } },
            new { dayOfWeek = 6, ranges = Array.Empty<object>() },
        },
    };

    /// <summary>Today's date in Nepal (UTC + 5:45).</summary>
    private DateOnly Today() => DateOnly.FromDateTime(_factory.Clock.UtcNow.UtcDateTime.AddMinutes(345));

    private static string FormatDate(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private Task<TestAccount> Customer() => TestAccounts.CreateAsync(_factory, [RoleId.Customer]);

    private Task<HttpResponseMessage> Start(TestAccount user, string type) =>
        _client.SendAsync(user, HttpMethod.Post, ApplicationsUrl, new { type }, idempotencyKey: true);

    private Task<HttpResponseMessage> Put(TestAccount user, Guid id, string step, object body, string? etag) =>
        _client.SendAsync(user, HttpMethod.Put, $"{ApplicationsUrl}/{id}/{step}", body, ifMatch: etag);

    private Task<HttpResponseMessage> Submit(TestAccount user, Guid id, string version = Terms) =>
        _client.SendAsync(user, HttpMethod.Post, $"{ApplicationsUrl}/{id}/submit",
            new { providerAgreementVersion = version, confirmInformationTrue = true }, idempotencyKey: true);

    private async Task<string> StepOk(TestAccount user, Guid id, string step, object body, string? etag)
    {
        var response = await Put(user, id, step, body, etag);
        var details = $"{step}: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}";
        Assert.True(response.StatusCode == HttpStatusCode.OK, details);
        return (await Json(response)).GetProperty("_etag").GetString()!;
    }

    /// <summary>The first field error code, or the top-level error code when there are no field errors.</summary>
    private static async Task<string?> FieldCode(HttpResponseMessage response)
    {
        var body = await Json(response);
        return body.TryGetProperty("errors", out var errors)
            ? errors.EnumerateObject().First().Value[0].GetString()
            : body.GetProperty("code").GetString();
    }

    private static async Task<string?> ErrorCode(HttpResponseMessage response) =>
        (await Json(response)).GetProperty("code").GetString();

    private async Task<Guid> UploadAsync(TestAccount user, byte[] content, string purpose)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/uploads");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", user.AccessToken);
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        request.Content = new MultipartFormDataContent
        {
            { new ByteArrayContent(content), "file", "f.bin" },
            { new StringContent(purpose), "purpose" },
        };

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await Json(response)).GetProperty("uploadId").GetGuid();
    }

    /// <summary>The body, plus the ETag header copied in as "_etag" for convenience.</summary>
    private static async Task<JsonElement> Json(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        if (response.Headers.ETag is { } etag && text.StartsWith('{'))
        {
            text = "{\"_etag\":" + JsonSerializer.Serialize(etag.Tag.Trim('"')) + "," + text[1..];
        }

        return JsonDocument.Parse(text).RootElement.Clone();
    }
}
