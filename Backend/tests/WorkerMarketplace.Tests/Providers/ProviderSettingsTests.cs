using System.Globalization;
using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;

namespace WorkerMarketplace.Tests.Providers;

/// <summary>Provider settings after approval on the real SQL Server. Rolled back per test.</summary>
[Collection(DatabaseCollection.Name)]
public sealed class ProviderSettingsTests : IDisposable
{
    private const string Profile = "/api/v1/provider/profile";
    private const string DutyStatus = "/api/v1/provider/duty-status";
    private const string Services = "/api/v1/provider/services";
    private const string Rates = "/api/v1/provider/rates";
    private const string Areas = "/api/v1/provider/areas";
    private const string Availability = "/api/v1/provider/availability";
    private const string DaysOff = "/api/v1/provider/days-off";

    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public ProviderSettingsTests()
    {
        _factory = new AuthApiFactory(DatabaseFactAttribute.ConnectionString ?? "Data Source=(none)");
        _client = _factory.CreateHttpsClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    // ---------- profile and duty ----------

    [DatabaseFact]
    public async Task Profile_shows_labels_and_why_the_worker_is_not_bookable_yet()
    {
        var worker = await ApprovedWorkerAsync();

        var profile = await Json(await Send(worker.Account, HttpMethod.Get, Profile));

        Assert.Equal("Approved", profile.GetProperty("status").GetString());
        Assert.Contains(profile.GetProperty("badges").EnumerateArray(),
            badge => badge.GetProperty("badge").GetString() == "IdVerified");
        Assert.False(profile.GetProperty("bookability").GetProperty("isBookable").GetBoolean());
        Assert.Equal(["OffDuty"], Reasons(profile));
    }

    [DatabaseFact]
    public async Task Going_on_duty_makes_the_worker_bookable_and_needs_the_current_etag()
    {
        var worker = await ApprovedWorkerAsync();
        var duty = await Send(worker.Account, HttpMethod.Get, DutyStatus);
        var dutyBody = await Json(duty);

        var staleUpdate = await Send(worker.Account, HttpMethod.Put, DutyStatus,
            new { isOnDuty = true }, "AAAAAAAAAAA=");
        var update = await Send(worker.Account, HttpMethod.Put, DutyStatus, new { isOnDuty = true }, Etag(duty));
        var profile = await Json(await Send(worker.Account, HttpMethod.Get, Profile));

        Assert.Equal("Individual", dutyBody.GetProperty("scope").GetString());
        Assert.Equal(HttpStatusCode.PreconditionFailed, staleUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        Assert.True(profile.GetProperty("bookability").GetProperty("isBookable").GetBoolean());
    }

    [DatabaseFact]
    public async Task Unapproved_applicants_and_customers_cant_use_provider_settings()
    {
        var data = await ProviderTestData.CreateAsync(_factory);
        var (user, _) = await new ProviderJourney(_factory, _client, data).SubmittedIndividualAsync();
        var applicant = await TestAccounts.AddSessionAsync(_factory, user, ClientApp.ProviderApp,
            RoleId.IndividualWorker);

        var asApplicant = await Json(await Send(applicant, HttpMethod.Get, Profile));
        var asCustomer = await Send(user, HttpMethod.Get, Services);

        Assert.Equal("PROVIDER_NOT_APPROVED", asApplicant.GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, asCustomer.StatusCode);
    }

    [DatabaseFact]
    public async Task Bio_and_photo_can_be_edited_but_display_name_cannot()
    {
        var worker = await ApprovedWorkerAsync();
        var etag = Etag(await Send(worker.Account, HttpMethod.Get, Profile));

        var bioTooLong = await Send(worker.Account, HttpMethod.Put, Profile,
            new { bioEn = new string('a', 501) }, etag);
        var displayName = await Send(worker.Account, HttpMethod.Put, Profile, new { displayName = "Me" }, etag);
        var saved = await Json(await Send(worker.Account, HttpMethod.Put, Profile,
            new { bioEn = "8 years fixing taps.", removePhoto = true }, etag));
        var staleEdit = await Send(worker.Account, HttpMethod.Put, Profile, new { bioEn = "x" }, etag);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, bioTooLong.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, displayName.StatusCode);
        Assert.Equal("8 years fixing taps.", saved.GetProperty("bioEn").GetString());
        Assert.Equal(JsonValueKind.Null, saved.GetProperty("photo").ValueKind);
        Assert.Equal(HttpStatusCode.PreconditionFailed, staleEdit.StatusCode);
    }

    // ---------- services, rates and admin price changes ----------

    [DatabaseFact]
    public async Task Adding_services_needs_rates_inside_the_range()
    {
        var worker = await ApprovedWorkerAsync();
        var services = await Send(worker.Account, HttpMethod.Get, Services);
        var current = await Json(services);
        var secondService = await AddFixedServiceAsync(worker.Data, "Pipe fix (test)", 700, 1200);
        var fixedService = worker.Data.FixedService;

        var withoutRate = await Send(worker.Account, HttpMethod.Put, Services, new
        {
            services = new object[] { new { serviceId = fixedService }, new { serviceId = secondService } },
        }, Etag(services));
        var tooLow = await Json(await Send(worker.Account, HttpMethod.Put, Services, new
        {
            services = new object[] { new { serviceId = fixedService }, new { serviceId = secondService, rate = 500 } },
        }, Etag(services)));
        var saved = await Json(await Send(worker.Account, HttpMethod.Put, Services, new
        {
            services = new object[]
            {
                new { serviceId = secondService, rate = 800 }, new { serviceId = worker.Data.QuotationService },
            },
            experienceYears = 9,
        }, Etag(services)));

        Assert.Equal(600, current.GetProperty("items")[0].GetProperty("rate").GetDecimal());
        Assert.Equal(5, current.GetProperty("experienceYears").GetInt32());
        Assert.Equal("REQUIRED", await FieldCode(withoutRate));
        Assert.Equal("RATE_OUT_OF_RANGE", tooLow.GetProperty("code").GetString());
        Assert.Equal(2, saved.GetProperty("items").GetArrayLength());
        Assert.Equal(9, saved.GetProperty("experienceYears").GetInt32());

        // The first service was dropped from the list: it is hidden, not deleted.
        await _factory.WithDbAsync(async db =>
        {
            var providerId = await db.Set<Provider>()
                .Where(p => p.OwnerUserId == worker.Account.UserId).Select(p => p.Id).SingleAsync();
            var hiddenCount = await db.Set<ProviderService>()
                .CountAsync(s => s.ProviderId == providerId && !s.IsActive);
            Assert.Equal(1, hiddenCount);
        });
    }

    [DatabaseFact]
    public async Task Admin_narrowing_a_range_needs_an_up_to_date_preview_and_pauses_the_rate()
    {
        var worker = await ApprovedWorkerAsync();
        var pricingRule = $"/api/v1/admin/pricing-rules/{worker.Data.FixedService}";
        var reason = new { text = "Market review: minimum raised." };
        var serviceEtag = await PricingEtagAsync(worker);

        var preview = await Json(await Send(worker.Reviewer, HttpMethod.Post, $"{pricingRule}/preview",
            new { minPrice = 700, maxPrice = 900 }));
        var outdated = await Json(await Send(worker.Reviewer, HttpMethod.Put, pricingRule,
            new { minPrice = 700, maxPrice = 900, expectedAffectedProviderCount = 0, reason }, serviceEtag, key: true));
        var changed = await Json(await Send(worker.Reviewer, HttpMethod.Put, pricingRule,
            new { minPrice = 700, maxPrice = 900, expectedAffectedProviderCount = 1, reason }, serviceEtag, key: true));
        var profile = await Json(await Send(worker.Account, HttpMethod.Get, Profile));

        Assert.Equal(1, preview.GetProperty("affectedProviderCount").GetInt32());
        Assert.Equal("Ram K.", preview.GetProperty("affectedProviders")[0].GetProperty("displayName").GetString());
        Assert.Equal("PREVIEW_OUTDATED", outdated.GetProperty("code").GetString());
        Assert.Equal(1, changed.GetProperty("ratesMadeInactive").GetInt32());
        Assert.Equal(1, profile.GetProperty("bookability").GetProperty("outOfRangeServiceCount").GetInt32());
        Assert.Contains("NoActiveRates", Reasons(profile));
    }

    [DatabaseFact]
    public async Task Rate_left_out_of_range_by_the_admin_is_active_again_once_the_worker_fixes_it()
    {
        var worker = await ApprovedWorkerAsync();
        var pricingRule = $"/api/v1/admin/pricing-rules/{worker.Data.FixedService}";
        var serviceEtag = await PricingEtagAsync(worker);
        await Send(worker.Reviewer, HttpMethod.Post, $"{pricingRule}/preview", new { minPrice = 700, maxPrice = 900 });
        var changed = await Send(worker.Reviewer, HttpMethod.Put, pricingRule, new
        {
            minPrice = 700, maxPrice = 900, expectedAffectedProviderCount = 1,
            reason = new { text = "Market review: minimum raised." },
        }, serviceEtag, key: true);
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var services = await Send(worker.Account, HttpMethod.Get, Services);
        var servicesBody = await Json(services);

        var notOffered = await Send(worker.Account, HttpMethod.Put, Rates,
            new { rates = new[] { new { serviceId = worker.Data.QuotationService, rate = 750 } } }, Etag(services));
        var stillTooLow = await Json(await Send(worker.Account, HttpMethod.Put, Rates,
            new { rates = new[] { new { serviceId = worker.Data.FixedService, rate = 650 } } }, Etag(services)));
        var fixedRate = await Json(await Send(worker.Account, HttpMethod.Put, Rates,
            new { rates = new[] { new { serviceId = worker.Data.FixedService, rate = 750 } } }, Etag(services)));

        Assert.Equal("OutOfRange", servicesBody.GetProperty("items")[0].GetProperty("rateStatus").GetString());
        Assert.Equal("SERVICE_NOT_OFFERED", await FieldCode(notOffered));
        Assert.Equal("RATE_OUT_OF_RANGE", stillTooLow.GetProperty("code").GetString());
        Assert.Equal("Active", fixedRate.GetProperty("items")[0].GetProperty("rateStatus").GetString());
    }

    // ---------- areas and hours ----------

    [DatabaseFact]
    public async Task New_wards_must_be_enabled_and_at_least_one_ward_is_needed()
    {
        var worker = await ApprovedWorkerAsync();
        var areas = await Send(worker.Account, HttpMethod.Get, Areas);
        var areasBody = await Json(areas);

        var disabledWard = await Send(worker.Account, HttpMethod.Put, Areas,
            new { wardIds = new[] { worker.Data.EnabledWard, worker.Data.DisabledWard } }, Etag(areas));
        var noWards = await Send(worker.Account, HttpMethod.Put, Areas,
            new { wardIds = Array.Empty<int>() }, Etag(areas));

        Assert.Equal("Test Metro", areasBody.GetProperty("items")[0].GetProperty("municipalityName").GetString());
        Assert.Equal("AREA_NOT_ENABLED", await FieldCode(disabledWard));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, noWards.StatusCode);
    }

    [DatabaseFact]
    public async Task Worker_may_keep_a_ward_the_admin_switched_off_after_they_chose_it()
    {
        var worker = await ApprovedWorkerAsync();
        var areas = await Send(worker.Account, HttpMethod.Get, Areas);
        await _factory.WithDbAsync(async db =>
        {
            var ward = await db.Set<Ward>().SingleAsync(w => w.Id == worker.Data.EnabledWard);
            ward.IsEnabled = false;
            await db.SaveChangesAsync();
        });

        var kept = await Json(await Send(worker.Account, HttpMethod.Put, Areas,
            new { wardIds = new[] { worker.Data.EnabledWard, worker.Data.SecondWard } }, Etag(areas)));

        Assert.Contains(kept.GetProperty("items")[0].GetProperty("wards").EnumerateArray(),
            ward => !ward.GetProperty("isEnabled").GetBoolean());
    }

    [DatabaseFact]
    public async Task Weekly_hours_can_be_emptied_and_edits_conflict_across_devices()
    {
        var worker = await ApprovedWorkerAsync();
        var hours = await Send(worker.Account, HttpMethod.Get, Availability);
        var hoursBody = await Json(hours);
        var overlappingRanges = new
        {
            weekly = new[]
            {
                new
                {
                    dayOfWeek = 1,
                    ranges = new[] { new { start = "09:00", end = "12:00" }, new { start = "11:00", end = "13:00" } },
                },
            },
        };
        var noHours = new { weekly = Array.Empty<object>() };

        var overlap = await Send(worker.Account, HttpMethod.Put, Availability, overlappingRanges, Etag(hours));
        var emptied = await Send(worker.Account, HttpMethod.Put, Availability, noHours, Etag(hours));
        var staleEdit = await Send(worker.Account, HttpMethod.Put, Availability, noHours, Etag(hours));
        var profile = await Json(await Send(worker.Account, HttpMethod.Get, Profile));

        Assert.Equal("Provider", hoursBody.GetProperty("scope").GetString());
        Assert.Equal("RANGE_OVERLAP", await FieldCode(overlap));
        Assert.Equal(HttpStatusCode.OK, emptied.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, staleEdit.StatusCode);
        Assert.Contains("NoHours", Reasons(profile));
    }

    // ---------- days off ----------

    [DatabaseFact]
    public async Task Days_off_are_added_for_future_dates_within_30_days_and_listed()
    {
        var worker = await ApprovedWorkerAsync();
        var today = NepalToday();

        var added = await Json(await Send(worker.Account, HttpMethod.Post, DaysOff, new
        {
            fromDate = FormatDate(today.AddDays(5)), toDate = FormatDate(today.AddDays(6)), note = "Family wedding",
        }, key: true));
        var tooLong = await Send(worker.Account, HttpMethod.Post, DaysOff,
            new { fromDate = FormatDate(today.AddDays(1)), toDate = FormatDate(today.AddDays(31)) }, key: true);
        var inPast = await Send(worker.Account, HttpMethod.Post, DaysOff,
            new { fromDate = FormatDate(today.AddDays(-1)) }, key: true);
        var companyDay = await Send(worker.Account, HttpMethod.Post, DaysOff,
            new { scope = "Company", fromDate = FormatDate(today.AddDays(3)) }, key: true);
        var list = await Json(await Send(worker.Account, HttpMethod.Get, DaysOff));

        Assert.Equal(2, added.GetProperty("items").GetArrayLength());
        Assert.Equal(0, added.GetProperty("overlappingBookingCount").GetInt32());
        Assert.Equal("RANGE_TOO_LONG", await FieldCode(tooLong));
        Assert.Equal("DATE_IN_PAST", await FieldCode(inPast));
        Assert.Equal(HttpStatusCode.Forbidden, companyDay.StatusCode);
        Assert.Equal(2, list.GetProperty("items").GetArrayLength());
    }

    [DatabaseFact]
    public async Task Removed_day_off_is_hidden_and_reused_when_added_again()
    {
        var worker = await ApprovedWorkerAsync();
        var today = NepalToday();
        await Send(worker.Account, HttpMethod.Post, DaysOff,
            new { fromDate = FormatDate(today.AddDays(5)), toDate = FormatDate(today.AddDays(6)) }, key: true);
        var listBefore = await Json(await Send(worker.Account, HttpMethod.Get, DaysOff));
        var firstId = listBefore.GetProperty("items")[0].GetProperty("dayOffId").GetGuid();

        var removed = await Send(worker.Account, HttpMethod.Delete, $"{DaysOff}/{firstId}");
        var removedAgain = await Send(worker.Account, HttpMethod.Delete, $"{DaysOff}/{firstId}");
        var list = await Json(await Send(worker.Account, HttpMethod.Get, DaysOff));
        var addedAgain = await Json(await Send(worker.Account, HttpMethod.Post, DaysOff,
            new { fromDate = FormatDate(today.AddDays(5)) }, key: true));

        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, removedAgain.StatusCode);
        Assert.Single(list.GetProperty("items").EnumerateArray());

        // The removed day is kept, hidden, so history stays; adding it again brings the same row back.
        Assert.Equal(firstId, addedAgain.GetProperty("items")[0].GetProperty("dayOffId").GetGuid());
    }

    // ---------- companies and members ----------

    [DatabaseFact]
    public async Task Company_member_sets_own_hours_but_cannot_touch_company_hours_or_profile()
    {
        var company = await CompanyWithMemberAsync();
        var member = company.Member;

        var companyHours = await Send(member, HttpMethod.Get, $"{Availability}?scope=Provider");
        var ownHours = await Send(member, HttpMethod.Get, Availability);
        var ownHoursBody = await Json(ownHours);
        var saved = await Json(await Send(member, HttpMethod.Put, Availability, new
        {
            weekly = new[] { new { dayOfWeek = 3, ranges = new[] { new { start = "08:00", end = "12:00" } } } },
        }, Etag(ownHours)));
        var companyProfile = await Send(member, HttpMethod.Get, Profile);

        Assert.Equal(HttpStatusCode.Forbidden, companyHours.StatusCode);
        Assert.Equal("Self", ownHoursBody.GetProperty("scope").GetString());

        // Without hours of their own, members follow the company's hours.
        Assert.True(ownHoursBody.GetProperty("followsCompanyHours").GetBoolean());
        Assert.False(saved.GetProperty("followsCompanyHours").GetBoolean());
        Assert.Equal(HttpStatusCode.Forbidden, companyProfile.StatusCode);
    }

    [DatabaseFact]
    public async Task Company_member_adds_own_days_off_and_only_the_admin_manages_company_closed_days()
    {
        var company = await CompanyWithMemberAsync();
        var today = NepalToday();

        var ownDayOff = await Send(company.Member, HttpMethod.Post, DaysOff,
            new { fromDate = FormatDate(today.AddDays(2)) }, key: true);
        var memberCompanyDay = await Send(company.Member, HttpMethod.Post, DaysOff,
            new { scope = "Company", fromDate = FormatDate(today.AddDays(2)) }, key: true);
        var closed = await Json(await Send(company.Admin, HttpMethod.Post, DaysOff,
            new { scope = "Company", fromDate = FormatDate(today.AddDays(9)), note = "Dashain" }, key: true));
        var closedId = closed.GetProperty("items")[0].GetProperty("dayOffId").GetGuid();
        var closedDays = await Json(await Send(company.Admin, HttpMethod.Get, $"{DaysOff}?scope=Company"));
        var memberRemove = await Send(company.Member, HttpMethod.Delete, $"{DaysOff}/{closedId}");
        var adminRemove = await Send(company.Admin, HttpMethod.Delete, $"{DaysOff}/{closedId}");

        Assert.Equal(HttpStatusCode.Created, ownDayOff.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, memberCompanyDay.StatusCode);
        Assert.Single(closedDays.GetProperty("items").EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, memberRemove.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, adminRemove.StatusCode);
    }

    [DatabaseFact]
    public async Task Duty_is_per_member_and_an_unverified_company_admin_has_no_personal_duty()
    {
        var company = await CompanyWithMemberAsync();
        var duty = await Send(company.Member, HttpMethod.Get, DutyStatus);
        var dutyBody = await Json(duty);

        var onDuty = await Json(await Send(company.Member, HttpMethod.Put, DutyStatus,
            new { isOnDuty = true }, Etag(duty)));
        var adminDuty = await Send(company.Admin, HttpMethod.Get, DutyStatus);
        var companyProfile = await Json(await Send(company.Admin, HttpMethod.Get, Profile));

        Assert.Equal("Member", dutyBody.GetProperty("scope").GetString());
        Assert.True(onDuty.GetProperty("isOnDuty").GetBoolean());

        // The admin's own ID is not verified yet, so they cannot be assigned jobs and have no duty switch.
        Assert.Equal(HttpStatusCode.Forbidden, adminDuty.StatusCode);
        Assert.Equal("Company", companyProfile.GetProperty("type").GetString());
        Assert.Equal(JsonValueKind.Null, companyProfile.GetProperty("isOnDuty").ValueKind);
    }

    // ---------- setup helpers ----------

    private sealed record ApprovedWorker(TestAccount Account, ProviderTestData Data, TestAccount Reviewer);

    private sealed record CompanyAccounts(TestAccount Admin, TestAccount Member);

    private async Task<ApprovedWorker> ApprovedWorkerAsync()
    {
        var data = await ProviderTestData.CreateAsync(_factory);
        var journey = new ProviderJourney(_factory, _client, data);
        var reviewer = await TestAccounts.StaffAsync(_factory, "kyc.review", "pricing.manage");
        var (user, id) = await journey.SubmittedIndividualAsync();
        await ApproveAsync(reviewer, id);
        var account = await TestAccounts.AddSessionAsync(_factory, user, ClientApp.ProviderApp,
            RoleId.IndividualWorker);
        return new ApprovedWorker(account, data, reviewer);
    }

    /// <summary>
    /// An approved company with a verified, assignable member. The membership is created directly in the
    /// database to skip the invitation and ID check, which have their own tests.
    /// </summary>
    private async Task<CompanyAccounts> CompanyWithMemberAsync()
    {
        var data = await ProviderTestData.CreateAsync(_factory);
        var journey = new ProviderJourney(_factory, _client, data);
        var reviewer = await TestAccounts.StaffAsync(_factory, "kyc.review");
        var (owner, companyApplication) = await journey.SubmittedCompanyAsync();
        await ApproveAsync(reviewer, companyApplication);
        var admin = await TestAccounts.AddSessionAsync(_factory, owner, ClientApp.ProviderWeb, RoleId.CompanyAdmin);

        var memberUser = await TestAccounts.CreateAsync(_factory, [RoleId.Customer, RoleId.CompanyMember]);
        await _factory.WithDbAsync(async db =>
        {
            var company = await db.Set<Provider>()
                .SingleAsync(p => p.OwnerUserId == owner.UserId && p.Type == ProviderType.Company);
            db.Add(new WorkerProfile
            {
                UserId = memberUser.UserId, LegalFullName = "Mina Gurung", DateOfBirth = new DateOnly(1995, 1, 1),
                AddressText = "Patan", EmergencyContactName = "Ram", EmergencyContactPhone = "+9779851000001",
                IdVerifiedAt = DateTime.UtcNow,
            });
            db.Add(new CompanyMember
            {
                CompanyProviderId = company.Id, UserId = memberUser.UserId, MemberRole = MemberRole.Member,
                JoinedAt = DateTime.UtcNow, CanBeAssigned = true,
            });
            await db.SaveChangesAsync();
        });
        var member = await TestAccounts.AddSessionAsync(_factory, memberUser, ClientApp.ProviderApp,
            RoleId.CompanyMember);
        return new CompanyAccounts(admin, member);
    }

    private async Task ApproveAsync(TestAccount reviewer, Guid id)
    {
        var applicationUrl = $"/api/v1/admin/kyc-applications/{id}";
        await Send(reviewer, HttpMethod.Post, $"{applicationUrl}/start-review", new { }, key: true);
        var etag = Etag(await Send(reviewer, HttpMethod.Get, applicationUrl));

        var approved = await Send(reviewer, HttpMethod.Post, $"{applicationUrl}/approve", new { }, etag, key: true);

        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
    }

    private async Task<Guid> AddFixedServiceAsync(ProviderTestData data, string name, decimal min, decimal max)
    {
        Guid id = default;
        await _factory.WithDbAsync(async db =>
        {
            var categoryId = await db.Set<Core.Catalog.Service>()
                .Where(s => s.PublicId == data.FixedService).Select(s => s.CategoryId).SingleAsync();
            var service = new Core.Catalog.Service
            {
                CategoryId = categoryId, NameEn = name, NameNe = "नयाँ",
                BookingMode = Core.Catalog.BookingMode.FixedPrice, PriceBasis = Core.Catalog.PriceBasis.Fixed,
                MinPrice = min, MaxPrice = max, IsActive = true,
            };
            db.Add(service);
            await db.SaveChangesAsync();
            id = service.PublicId;
        });
        return id;
    }

    /// <summary>The fixed service's version for If-Match, read only when the reviewer can see pricing rules.</summary>
    private async Task<string> PricingEtagAsync(ApprovedWorker worker)
    {
        var pricingRules = await Send(worker.Reviewer, HttpMethod.Get, "/api/v1/admin/pricing-rules");
        return pricingRules.StatusCode == HttpStatusCode.OK ? await ServiceEtagAsync(worker.Data.FixedService) : "";
    }

    private async Task<string> ServiceEtagAsync(Guid serviceId)
    {
        var rowVersion = await _factory.WithDbValueAsync(db =>
            db.Set<Core.Catalog.Service>().Where(s => s.PublicId == serviceId).Select(s => s.RowVersion).SingleAsync());
        return Convert.ToBase64String(rowVersion);
    }

    // ---------- request helpers ----------

    /// <summary>Today in Nepal (UTC + 5:45), which is the date the API checks days off against.</summary>
    private DateOnly NepalToday() => DateOnly.FromDateTime(_factory.Clock.UtcNow.UtcDateTime.AddMinutes(345));

    private static string FormatDate(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private Task<HttpResponseMessage> Send(TestAccount account, HttpMethod method, string url, object? body = null,
        string? ifMatch = null, bool key = false) =>
        _client.SendAsync(account, method, url, body, idempotencyKey: key, ifMatch: ifMatch);

    private static string Etag(HttpResponseMessage response) => response.Headers.ETag!.Tag.Trim('"');

    private static List<string?> Reasons(JsonElement profile) =>
        profile.GetProperty("bookability").GetProperty("reasons").EnumerateArray().Select(r => r.GetString()).ToList();

    /// <summary>The first field error code, or the top-level code when there are no field errors.</summary>
    private static async Task<string?> FieldCode(HttpResponseMessage response)
    {
        var body = await Json(response);
        return body.TryGetProperty("errors", out var errors)
            ? errors.EnumerateObject().First().Value[0].GetString()
            : body.GetProperty("code").GetString();
    }

    private static Task<JsonElement> Json(HttpResponseMessage response) => ProviderJourney.Json(response);
}
