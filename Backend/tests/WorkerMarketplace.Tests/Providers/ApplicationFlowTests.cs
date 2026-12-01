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
/// Provider sign-up end to end on the real SQL Server (API_AUTH_CATALOG_PROVIDERS §6). Each test is one rolled-back
/// transaction with its own sample wards and services.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class ApplicationFlowTests : IDisposable
{
    private const string Terms = "draft-1";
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
    public async Task Customer_starts_an_individual_application()
    {
        var user = await Customer();

        var started = await Start(user, "Individual");

        Assert.Equal(HttpStatusCode.Created, started.StatusCode);
        var body = await Json(started);
        Assert.Equal("Draft", body.GetProperty("status").GetString());
        Assert.Equal(6, body.GetProperty("steps").GetArrayLength());
        Assert.All(body.GetProperty("steps").EnumerateArray(), s => Assert.Equal("Missing", s.GetProperty("state").GetString()));
        await _factory.WithDbAsync(async db =>
        {
            Assert.True(await db.Set<UserRole>().AnyAsync(r => r.UserId == user.UserId && r.RoleId == RoleId.IndividualWorker));
            Assert.Equal(ProviderStatus.Draft, (await db.Set<Provider>().SingleAsync(p => p.OwnerUserId == user.UserId)).Status);
        });

        var again = await Start(user, "Individual");
        Assert.Equal("APPLICATION_ALREADY_OPEN", (await Json(again)).GetProperty("code").GetString());

        var mine = await Json(await _client.SendAsync(user, HttpMethod.Get, "/api/v1/provider-applications/me"));
        Assert.Single(mine.GetProperty("items").EnumerateArray());
    }

    [DatabaseFact]
    public async Task One_identity_rules()
    {
        var companyOwner = await Customer();
        Assert.Equal(HttpStatusCode.Created, (await Start(companyOwner, "Company")).StatusCode);
        Assert.Equal("PROVIDER_IDENTITY_CONFLICT", (await Json(await Start(companyOwner, "Individual"))).GetProperty("code").GetString());

        var plain = await Customer();
        Assert.Equal("PROVIDER_IDENTITY_CONFLICT", (await Json(await Start(plain, "Member"))).GetProperty("code").GetString());
        Assert.Equal("PROVIDER_IDENTITY_CONFLICT", (await Json(await Start(plain, "IdChange"))).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.SendAsync(plain, HttpMethod.Post, "/api/v1/provider-applications",
            new { type = (string?)null }, idempotencyKey: true)).StatusCode);
    }

    [DatabaseFact]
    public async Task Rejected_applicants_wait_30_days()
    {
        var user = await Customer();
        var first = await Json(await Start(user, "Individual"));
        var firstId = first.GetProperty("applicationId").GetGuid();
        await _factory.WithDbAsync(async db =>
        {
            var app = await db.Set<ProviderApplication>().SingleAsync(a => a.PublicId == firstId);
            app.Status = ApplicationStatus.Rejected;
            app.DecisionNote = "Documents did not match.";
            var provider = await db.Set<Provider>().SingleAsync(p => p.Id == app.ProviderId);
            provider.Status = ProviderStatus.Rejected;
            provider.ReapplyAllowedAfterUtc = _factory.Clock.UtcNow.UtcDateTime.AddDays(20);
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

        var a = await Json(await _client.SendAsync(user, HttpMethod.Post, "/api/v1/provider-applications", new { type = "Individual" }, headers: headers));
        var b = await Json(await _client.SendAsync(user, HttpMethod.Post, "/api/v1/provider-applications", new { type = "Individual" }, headers: headers));

        Assert.Equal(a.GetProperty("applicationId").GetGuid(), b.GetProperty("applicationId").GetGuid());
        await _factory.WithDbAsync(async db => Assert.Equal(1, await db.Set<ProviderApplication>().CountAsync(x => x.ApplicantUserId == user.UserId)));
    }

    // ---------- the individual journey ----------

    [DatabaseFact]
    public async Task Individual_worker_completes_every_step_and_submits()
    {
        var data = await ProviderTestData.CreateAsync(_factory);
        var user = await Customer();
        var app = await Json(await Start(user, "Individual"));
        var id = app.GetProperty("applicationId").GetGuid();
        var etag = app.GetProperty("_etag").GetString();

        // Submitting too early lists what is missing.
        var early = await Json(await Submit(user, id));
        Assert.Equal("APPLICATION_INCOMPLETE", early.GetProperty("code").GetString());
        Assert.Equal("MISSING", early.GetProperty("errors").GetProperty("rates")[0].GetString());

        // Personal details: 18+, emergency contact not your own phone, display name "Hari T.".
        var photo = await UploadAsync(user, TestImages.JpegWithGps(), "ProfilePhoto");
        var personal = new
        {
            legalFullName = "Hari Prasad Thapa", dateOfBirth = Today().AddYears(-30).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), gender = "Male", photoUploadId = photo,
            addressText = "Kupondole, near the bridge", homeWardId = data.EnabledWard, emergencyContactName = "Sita Thapa",
            emergencyContactPhone = "9851098765", emergencyContactRelation = "Wife",
        };
        Assert.Equal("AGE_UNDER_18", await FieldCode(await Put(user, id, "personal", personal with { dateOfBirth = Today().AddYears(-17).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) }, etag)));
        var ownPhone = await _factory.WithDbValueAsync(db => db.Set<User>().Where(u => u.Id == user.UserId).Select(u => u.PhoneNumber!).SingleAsync());
        Assert.Equal("OWN_PHONE", await FieldCode(await Put(user, id, "personal", personal with { emergencyContactPhone = ownPhone[4..] }, etag)));
        etag = await StepOk(user, id, "personal", personal, etag);
        await _factory.WithDbAsync(async db => Assert.Equal("Hari T.", (await db.Set<Provider>().SingleAsync(p => p.OwnerUserId == user.UserId)).DisplayName));

        // Stale or missing ETag.
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Put(user, id, "personal", personal, "AAAAAAAAAAA=")).StatusCode);
        Assert.Equal((HttpStatusCode)428, (await Put(user, id, "personal", personal, null)).StatusCode);

        // ID documents.
        var front = await UploadAsync(user, TestImages.JpegWithGps(), "KycDocument");
        var back = await UploadAsync(user, TestImages.Pdf(), "KycDocument");
        var selfie = await UploadAsync(user, TestImages.PngWithMetadata(), "KycDocument");
        var bookingPhoto = await UploadAsync(user, TestImages.JpegWithGps(), "BookingPhoto");
        var documents = new { idDocumentKind = "Citizenship", frontUploadId = front, backUploadId = back, selfieUploadId = selfie, documentNumber = "27-01-76-04512", issueDistrictId = data.DistrictId, consentGiven = true };
        Assert.Equal("UPLOAD_INVALID", await FieldCode(await Put(user, id, "documents", documents with { backUploadId = bookingPhoto }, etag)));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Put(user, id, "documents", documents with { issueDistrictId = (short)32000 }, etag)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Put(user, id, "documents", documents with { consentGiven = false }, etag)).StatusCode);
        etag = await StepOk(user, id, "documents", documents, etag);

        // Services, then rates within the admin's range.
        Assert.Equal("SERVICE_INACTIVE", await FieldCode(await Put(user, id, "services",
            new { services = new[] { new { serviceId = data.InactiveService } }, experienceYears = 8 }, etag)));
        etag = await StepOk(user, id, "services", new { services = new[] { new { serviceId = data.FixedService }, new { serviceId = data.QuotationService } }, experienceYears = 8 }, etag);
        var outOfRange = await Json(await Put(user, id, "rates", new { rates = new[] { new { serviceId = data.FixedService, rate = 950 } } }, etag));
        Assert.Equal("RATE_OUT_OF_RANGE", outOfRange.GetProperty("code").GetString());
        Assert.Equal(900, outOfRange.GetProperty("allowedRanges")[0].GetProperty("maxPrice").GetDecimal());
        Assert.Equal("SERVICE_NOT_FIXED_PRICE", await FieldCode(await Put(user, id, "rates", new { rates = new[] { new { serviceId = data.QuotationService, rate = 500 } } }, etag)));
        etag = await StepOk(user, id, "rates", new { rates = new[] { new { serviceId = data.FixedService, rate = 650 } } }, etag);

        // Areas: only enabled wards.
        Assert.Equal("AREA_NOT_ENABLED", await FieldCode(await Put(user, id, "areas", new { wardIds = new[] { data.EnabledWard, data.DisabledWard } }, etag)));
        etag = await StepOk(user, id, "areas", new { wardIds = new[] { data.EnabledWard, data.SecondWard, data.EnabledWard } }, etag);

        // Weekly hours: 30-minute steps, start before end, no overlaps.
        Assert.Equal("TIME_STEP", await FieldCode(await Put(user, id, "availability", Week("09:15", "13:00"), etag)));
        Assert.Equal("END_BEFORE_START", await FieldCode(await Put(user, id, "availability", Week("13:00", "09:00"), etag)));
        Assert.Equal("RANGE_OVERLAP", await FieldCode(await Put(user, id, "availability",
            new { weekly = new[] { new { dayOfWeek = 0, ranges = new[] { new { start = "09:00", end = "13:00" }, new { start = "12:00", end = "14:00" } } } } }, etag)));
        var done = await Put(user, id, "availability", Week("09:00", "13:00"), etag);
        Assert.Equal(HttpStatusCode.OK, done.StatusCode);
        Assert.All((await Json(done)).GetProperty("steps").EnumerateArray(), s => Assert.Equal("Complete", s.GetProperty("state").GetString()));

        // Submit: current agreement version only; then it's locked.
        Assert.Equal("TERMS_VERSION_OUTDATED", (await Json(await Submit(user, id, "old-version"))).GetProperty("code").GetString());
        var submitted = await Submit(user, id);
        Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        Assert.Equal("Submitted", (await Json(submitted)).GetProperty("status").GetString());
        Assert.Equal("INVALID_STATE_TRANSITION", (await Json(await Submit(user, id))).GetProperty("code").GetString());
        Assert.Equal("INVALID_STATE_TRANSITION", (await Json(await Put(user, id, "areas", new { wardIds = new[] { data.EnabledWard } },
            (await Json(submitted)).GetProperty("_etag").GetString()))).GetProperty("code").GetString());

        await _factory.WithDbAsync(async db =>
        {
            Assert.Equal(ProviderStatus.Submitted, (await db.Set<Provider>().SingleAsync(p => p.OwnerUserId == user.UserId)).Status);
            Assert.Equal((byte)8, (await db.Set<WorkerProfile>().SingleAsync(w => w.UserId == user.UserId)).ExperienceYears);
            Assert.True(await db.Set<TermsAcceptance>().AnyAsync(t => t.UserId == user.UserId && t.DocumentType == TermsDocumentType.ProviderAgreement));
            Assert.Equal(2, await db.Set<ProviderServiceArea>().CountAsync(a => a.WardId == data.EnabledWard || a.WardId == data.SecondWard));
        });

        // The document number never reaches the logs.
        Assert.DoesNotContain(_factory.Logs.Lines, l => l.Contains("27-01-76-04512", StringComparison.Ordinal));
    }

    [DatabaseFact]
    public async Task Other_peoples_applications_look_like_they_dont_exist()
    {
        var owner = await Customer();
        var id = (await Json(await Start(owner, "Individual"))).GetProperty("applicationId").GetGuid();
        var stranger = await Customer();

        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(stranger, HttpMethod.Get, $"/api/v1/provider-applications/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Put(stranger, id, "areas", new { wardIds = new[] { 1 } }, "AAAAAAAAAAA=")).StatusCode);
        var staff = await TestAccounts.StaffAsync(_factory, "kyc.review");
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(staff, HttpMethod.Get, "/api/v1/provider-applications/me")).StatusCode);
    }

    // ---------- companies ----------

    [DatabaseFact]
    public async Task Company_details_and_documents()
    {
        var data = await ProviderTestData.CreateAsync(_factory);
        var owner = await Customer();
        var app = await Json(await Start(owner, "Company"));
        var id = app.GetProperty("applicationId").GetGuid();
        var etag = app.GetProperty("_etag").GetString();

        Assert.Equal("STEP_NOT_APPLICABLE", await FieldCode(await Put(owner, id, "personal", new
        {
            legalFullName = "X Y", dateOfBirth = "1990-01-01", addressText = "x", homeWardId = data.EnabledWard,
            emergencyContactName = "Z", emergencyContactPhone = "9851098765",
        }, etag)));

        var company = new
        {
            legalName = "Sparkle Cleaning Services Pvt. Ltd.", tradeName = "Sparkle Cleaners", registrationNo = "REG-" + Guid.NewGuid().ToString("N")[..8],
            panVatNo = "6" + Random.Shared.Next(10_000_000, 99_999_999), officeAddressText = "Pulchowk", officeWardId = data.EnabledWard,
            contactPhone = "9801234567", email = "office@example.com", representativeTitle = "Managing Director",
        };
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Put(owner, id, "company", company with { panVatNo = "12AB" }, etag)).StatusCode);
        etag = await StepOk(owner, id, "company", company, etag);
        await _factory.WithDbAsync(async db =>
        {
            var provider = await db.Set<Provider>().SingleAsync(p => p.OwnerUserId == owner.UserId && p.Type == ProviderType.Company);
            Assert.Equal("Sparkle Cleaners", provider.DisplayName);
            Assert.True(await db.Set<CompanyMember>().AnyAsync(m => m.UserId == owner.UserId && m.MemberRole == MemberRole.CompanyAdmin && !m.CanBeAssigned));
            Assert.True(await db.Set<UserRole>().AnyAsync(r => r.UserId == owner.UserId && r.RoleId == RoleId.CompanyAdmin));
        });

        // Another company with the same PAN number is refused without naming the first one.
        var rival = await Customer();
        var rivalApp = await Json(await Start(rival, "Company"));
        var clash = await Json(await Put(rival, rivalApp.GetProperty("applicationId").GetGuid(), "company",
            company with { registrationNo = "OTHER-" + Guid.NewGuid().ToString("N")[..6] }, rivalApp.GetProperty("_etag").GetString()));
        Assert.Equal("COMPANY_ALREADY_REGISTERED", clash.GetProperty("code").GetString());
        Assert.DoesNotContain("Sparkle", clash.GetRawText(), StringComparison.Ordinal);

        var docs = new
        {
            registrationCertificateUploadId = await UploadAsync(owner, TestImages.Pdf(), "KycDocument"),
            panVatCertificateUploadId = await UploadAsync(owner, TestImages.Pdf(), "KycDocument"),
            authorityLetterUploadId = await UploadAsync(owner, TestImages.JpegWithGps(), "KycDocument"),
            consentGiven = true,
        };
        var saved = await Json(await Put(owner, id, "company-documents", docs, etag));
        var steps = saved.GetProperty("steps").EnumerateArray().ToDictionary(s => s.GetProperty("step").GetString()!, s => s.GetProperty("state").GetString());
        Assert.Equal("Complete", steps["company"]);
        Assert.Equal("Complete", steps["company-documents"]);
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
                UserId = user.UserId, LegalFullName = "Hari Prasad Thapa", DateOfBirth = new DateOnly(1990, 1, 1), AddressText = "Kupondole",
                HomeWardId = data.EnabledWard, EmergencyContactName = "Sita", EmergencyContactPhone = "+9779851098765",
                IdVerifiedAtUtc = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
        });

        var app = await Json(await Start(user, "IdChange"));
        Assert.True(app.GetProperty("isReReview").GetBoolean());
        var saved = await Json(await Put(user, app.GetProperty("applicationId").GetGuid(), "personal", new
        {
            legalFullName = "Hari Prasad Thapa Magar", dateOfBirth = "1990-01-01", addressText = "Kupondole", homeWardId = data.EnabledWard,
            emergencyContactName = "Sita", emergencyContactPhone = "9851098765",
        }, app.GetProperty("_etag").GetString()));

        Assert.Equal("Hari Prasad Thapa Magar", saved.GetProperty("data").GetProperty("personal").GetProperty("legalFullName").GetString());
        await _factory.WithDbAsync(async db =>
            Assert.Equal("Hari Prasad Thapa", (await db.Set<WorkerProfile>().SingleAsync(w => w.UserId == user.UserId)).LegalFullName));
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
            var app = await db.Set<ProviderApplication>().SingleAsync(a => a.PublicId == id);
            app.Status = ApplicationStatus.ChangesRequested;
            app.DecisionNote = "Back side is blurred.";
            app.ReviewedAtUtc = DateTime.UtcNow;
            var back = await db.Set<KycDocument>().SingleAsync(d => d.ApplicationId == app.Id && d.DocumentType == KycDocumentType.CitizenshipBack);
            back.ReviewStatus = KycReviewStatus.Rejected;
            await db.SaveChangesAsync();
        });

        var view = await Json(await _client.SendAsync(user, HttpMethod.Get, $"/api/v1/provider-applications/{id}"));
        Assert.Equal("Back side is blurred.", view.GetProperty("decision").GetProperty("note").GetString());
        Assert.Equal("ChangesRequested", view.GetProperty("steps").EnumerateArray().Single(s => s.GetProperty("step").GetString() == "documents").GetProperty("state").GetString());

        var documents = new
        {
            idDocumentKind = "Citizenship", frontUploadId = await UploadAsync(user, TestImages.JpegWithGps(), "KycDocument"),
            backUploadId = await UploadAsync(user, TestImages.JpegWithGps(), "KycDocument"), selfieUploadId = await UploadAsync(user, TestImages.JpegWithGps(), "KycDocument"),
            documentNumber = "27-01-76-04512", issueDistrictId = data.DistrictId, consentGiven = true,
        };
        Assert.Equal(HttpStatusCode.OK, (await Put(user, id, "documents", documents, view.GetProperty("_etag").GetString())).StatusCode);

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

        etag = await StepOk(user, id, "areas", new { wardIds = new[] { data.SecondWard } }, etag);
        etag = await StepOk(user, id, "availability", Week("08:00", "12:00"), etag);
        var view = await Json(await Put(user, id, "documents", new
        {
            idDocumentKind = "NationalId", frontUploadId = await UploadAsync(user, TestImages.JpegWithGps(), "KycDocument"),
            backUploadId = await UploadAsync(user, TestImages.JpegWithGps(), "KycDocument"), selfieUploadId = await UploadAsync(user, TestImages.JpegWithGps(), "KycDocument"),
            documentNumber = "NID-123", issueDistrictId = data.DistrictId, consentGiven = true,
        }, etag));

        // The application shows only the current values...
        Assert.Equal([data.SecondWard], view.GetProperty("data").GetProperty("wardIds").EnumerateArray().Select(w => w.GetInt32()));
        Assert.Equal("08:00", view.GetProperty("data").GetProperty("weekly")[0].GetProperty("ranges")[0].GetProperty("start").GetString());
        Assert.Equal(3, view.GetProperty("data").GetProperty("documents").GetArrayLength());

        // ...while the old rows are still in the database, hidden (IsActive = 0).
        await _factory.WithDbAsync(async db =>
        {
            var provider = await db.Set<Provider>().SingleAsync(p => p.OwnerUserId == user.UserId);
            Assert.False((await db.Set<ProviderServiceArea>().SingleAsync(a => a.ProviderId == provider.Id && a.WardId == data.EnabledWard)).IsActive);
            Assert.Equal(1, await db.Set<AvailabilityRule>().CountAsync(r => r.ProviderId == provider.Id && !r.IsActive));
            var app = await db.Set<ProviderApplication>().SingleAsync(a => a.PublicId == id);
            Assert.Equal(3, await db.Set<KycDocument>().CountAsync(d => d.ApplicationId == app.Id && !d.IsActive));
            Assert.Equal(3, await db.Set<KycDocument>().CountAsync(d => d.ApplicationId == app.Id && d.IsActive));
        });

        // Adding a ward back re-uses (re-shows) its old row.
        await StepOk(user, id, "areas", new { wardIds = new[] { data.EnabledWard, data.SecondWard } }, view.GetProperty("_etag").GetString());
        await _factory.WithDbAsync(async db =>
            Assert.True((await db.Set<ProviderServiceArea>().SingleAsync(a => a.WardId == data.EnabledWard)).IsActive));
    }

    // ---------- helpers ----------

    private async Task<(Guid Id, string Etag)> CompleteIndividualAsync(TestAccount user, ProviderTestData data)
    {
        var app = await Json(await Start(user, "Individual"));
        var id = app.GetProperty("applicationId").GetGuid();
        var etag = app.GetProperty("_etag").GetString()!;
        etag = await StepOk(user, id, "personal", new
        {
            legalFullName = "Ram Bahadur Karki", dateOfBirth = "1990-05-05", photoUploadId = await UploadAsync(user, TestImages.JpegWithGps(), "ProfilePhoto"),
            addressText = "Baneshwor", homeWardId = data.EnabledWard, emergencyContactName = "Gita", emergencyContactPhone = "9851000000",
        }, etag);
        etag = await StepOk(user, id, "documents", new
        {
            idDocumentKind = "Citizenship", frontUploadId = await UploadAsync(user, TestImages.JpegWithGps(), "KycDocument"),
            backUploadId = await UploadAsync(user, TestImages.JpegWithGps(), "KycDocument"), selfieUploadId = await UploadAsync(user, TestImages.JpegWithGps(), "KycDocument"),
            documentNumber = "11-22-33", issueDistrictId = data.DistrictId, consentGiven = true,
        }, etag);
        etag = await StepOk(user, id, "services", new { services = new[] { new { serviceId = data.FixedService } }, experienceYears = 3 }, etag);
        etag = await StepOk(user, id, "rates", new { rates = new[] { new { serviceId = data.FixedService, rate = 500 } } }, etag);
        etag = await StepOk(user, id, "areas", new { wardIds = new[] { data.EnabledWard } }, etag);
        etag = await StepOk(user, id, "availability", Week("10:00", "16:00"), etag);
        return (id, etag);
    }

    private static object Week(string start, string end) =>
        new { weekly = new[] { new { dayOfWeek = 0, ranges = new object[] { new { start, end } } }, new { dayOfWeek = 6, ranges = Array.Empty<object>() } } };

    private DateOnly Today() => DateOnly.FromDateTime(_factory.Clock.UtcNow.UtcDateTime.AddMinutes(345));

    private Task<TestAccount> Customer() => TestAccounts.CreateAsync(_factory, [RoleId.Customer]);

    private Task<HttpResponseMessage> Start(TestAccount user, string type) =>
        _client.SendAsync(user, HttpMethod.Post, "/api/v1/provider-applications", new { type }, idempotencyKey: true);

    private Task<HttpResponseMessage> Put(TestAccount user, Guid id, string step, object body, string? etag) =>
        _client.SendAsync(user, HttpMethod.Put, $"/api/v1/provider-applications/{id}/{step}", body, ifMatch: etag);

    private Task<HttpResponseMessage> Submit(TestAccount user, Guid id, string version = Terms) =>
        _client.SendAsync(user, HttpMethod.Post, $"/api/v1/provider-applications/{id}/submit",
            new { providerAgreementVersion = version, confirmInformationTrue = true }, idempotencyKey: true);

    private async Task<string> StepOk(TestAccount user, Guid id, string step, object body, string? etag)
    {
        var response = await Put(user, id, step, body, etag);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{step}: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        return (await Json(response)).GetProperty("_etag").GetString()!;
    }

    private static async Task<string?> FieldCode(HttpResponseMessage response)
    {
        var body = await Json(response);
        return body.TryGetProperty("errors", out var errors) ? errors.EnumerateObject().First().Value[0].GetString() : body.GetProperty("code").GetString();
    }

    private async Task<Guid> UploadAsync(TestAccount user, byte[] content, string purpose)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/uploads");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", user.AccessToken);
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        var form = new MultipartFormDataContent { { new ByteArrayContent(content), "file", "f.bin" }, { new StringContent(purpose), "purpose" } };
        request.Content = form;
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
