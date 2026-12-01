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

/// <summary>Provider settings after approval on the real SQL Server (API_AUTH_CATALOG_PROVIDERS §7). Rolled back per test.</summary>
[Collection(DatabaseCollection.Name)]
public sealed class ProviderSettingsTests : IDisposable
{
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

    // ---------- setup ----------

    private sealed record Approved(TestAccount Account, ProviderTestData Data, TestAccount Reviewer);

    private async Task<Approved> ApprovedWorkerAsync()
    {
        var data = await ProviderTestData.CreateAsync(_factory);
        var journey = new ProviderJourney(_factory, _client, data);
        var reviewer = await TestAccounts.StaffAsync(_factory, "kyc.review", "pricing.manage");
        var (user, id) = await journey.SubmittedIndividualAsync();
        await ApproveAsync(reviewer, id);
        return new Approved(await TestAccounts.AddSessionAsync(_factory, user, ClientApp.ProviderApp, RoleId.IndividualWorker), data, reviewer);
    }

    private async Task ApproveAsync(TestAccount reviewer, Guid id)
    {
        await Send(reviewer, HttpMethod.Post, $"/api/v1/admin/kyc-applications/{id}/start-review", new { }, key: true);
        var etag = (await Send(reviewer, HttpMethod.Get, $"/api/v1/admin/kyc-applications/{id}")).Headers.ETag!.Tag.Trim('"');
        var approved = await Send(reviewer, HttpMethod.Post, $"/api/v1/admin/kyc-applications/{id}/approve", new { }, etag, key: true);
        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
    }

    // ---------- profile and duty ----------

    [DatabaseFact]
    public async Task Profile_shows_labels_and_why_the_worker_is_not_bookable_yet()
    {
        var w = await ApprovedWorkerAsync();

        var profile = await Json(await Send(w.Account, HttpMethod.Get, "/api/v1/provider/profile"));
        Assert.Equal("Approved", profile.GetProperty("status").GetString());
        Assert.Contains(profile.GetProperty("badges").EnumerateArray(), b => b.GetProperty("badge").GetString() == "IdVerified");
        Assert.False(profile.GetProperty("bookability").GetProperty("isBookable").GetBoolean());
        Assert.Equal(["OffDuty"], Reasons(profile));

        var duty = await Send(w.Account, HttpMethod.Get, "/api/v1/provider/duty-status");
        Assert.Equal("Individual", (await Json(duty)).GetProperty("scope").GetString());
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Send(w.Account, HttpMethod.Put, "/api/v1/provider/duty-status", new { isOnDuty = true }, "AAAAAAAAAAA=")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(w.Account, HttpMethod.Put, "/api/v1/provider/duty-status", new { isOnDuty = true }, Etag(duty))).StatusCode);

        var now = await Json(await Send(w.Account, HttpMethod.Get, "/api/v1/provider/profile"));
        Assert.True(now.GetProperty("bookability").GetProperty("isBookable").GetBoolean());
    }

    [DatabaseFact]
    public async Task Unapproved_applicants_and_customers_cant_use_provider_settings()
    {
        var data = await ProviderTestData.CreateAsync(_factory);
        var (user, _) = await new ProviderJourney(_factory, _client, data).SubmittedIndividualAsync();
        var applicant = await TestAccounts.AddSessionAsync(_factory, user, ClientApp.ProviderApp, RoleId.IndividualWorker);

        var response = await Send(applicant, HttpMethod.Get, "/api/v1/provider/profile");
        Assert.Equal("PROVIDER_NOT_APPROVED", (await Json(response)).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(user, HttpMethod.Get, "/api/v1/provider/services")).StatusCode);
    }

    [DatabaseFact]
    public async Task Bio_and_photo_edits()
    {
        var w = await ApprovedWorkerAsync();
        var etag = Etag(await Send(w.Account, HttpMethod.Get, "/api/v1/provider/profile"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Send(w.Account, HttpMethod.Put, "/api/v1/provider/profile", new { bioEn = new string('a', 501) }, etag)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(w.Account, HttpMethod.Put, "/api/v1/provider/profile", new { displayName = "Me" }, etag)).StatusCode);
        var ok = await Json(await Send(w.Account, HttpMethod.Put, "/api/v1/provider/profile", new { bioEn = "8 years fixing taps.", removePhoto = true }, etag));
        Assert.Equal("8 years fixing taps.", ok.GetProperty("bioEn").GetString());
        Assert.Equal(JsonValueKind.Null, ok.GetProperty("photo").ValueKind);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Send(w.Account, HttpMethod.Put, "/api/v1/provider/profile", new { bioEn = "x" }, etag)).StatusCode);
    }

    // ---------- services, rates and admin price changes ----------

    [DatabaseFact]
    public async Task Adding_services_needs_rates_inside_the_range()
    {
        var w = await ApprovedWorkerAsync();
        var services = await Send(w.Account, HttpMethod.Get, "/api/v1/provider/services");
        var current = await Json(services);
        Assert.Equal(600, current.GetProperty("items")[0].GetProperty("rate").GetDecimal());
        Assert.Equal(5, current.GetProperty("experienceYears").GetInt32());

        // A second fixed-price service in the same category.
        var second = await AddFixedServiceAsync(w.Data, "Pipe fix (test)", 700, 1200);
        Assert.Equal("REQUIRED", await FieldCode(await Send(w.Account, HttpMethod.Put, "/api/v1/provider/services",
            new { services = new object[] { new { serviceId = w.Data.FixedService }, new { serviceId = second } } }, Etag(services))));
        var tooLow = await Json(await Send(w.Account, HttpMethod.Put, "/api/v1/provider/services",
            new { services = new object[] { new { serviceId = w.Data.FixedService }, new { serviceId = second, rate = 500 } } }, Etag(services)));
        Assert.Equal("RATE_OUT_OF_RANGE", tooLow.GetProperty("code").GetString());

        var saved = await Json(await Send(w.Account, HttpMethod.Put, "/api/v1/provider/services",
            new { services = new object[] { new { serviceId = second, rate = 800 }, new { serviceId = w.Data.QuotationService } }, experienceYears = 9 }, Etag(services)));
        Assert.Equal(2, saved.GetProperty("items").GetArrayLength()); // the first service was removed (hidden)
        Assert.Equal(9, saved.GetProperty("experienceYears").GetInt32());
        await _factory.WithDbAsync(async db =>
            Assert.Equal(1, await db.Set<ProviderService>().CountAsync(s => s.ProviderId == db.Set<Provider>().Single(p => p.OwnerUserId == w.Account.UserId).Id && !s.IsActive)));
    }

    [DatabaseFact]
    public async Task Admin_narrowing_a_range_puts_a_rate_out_of_range_until_the_worker_fixes_it()
    {
        var w = await ApprovedWorkerAsync();
        var serviceEtag = (await Send(w.Reviewer, HttpMethod.Get, "/api/v1/admin/pricing-rules")).StatusCode == HttpStatusCode.OK
            ? await ServiceEtagAsync(w.Data.FixedService) : "";

        var preview = await Json(await Send(w.Reviewer, HttpMethod.Post, $"/api/v1/admin/pricing-rules/{w.Data.FixedService}/preview", new { minPrice = 700, maxPrice = 900 }));
        Assert.Equal(1, preview.GetProperty("affectedProviderCount").GetInt32());
        Assert.Equal("Ram K.", preview.GetProperty("affectedProviders")[0].GetProperty("displayName").GetString());

        var reason = new { text = "Market review: minimum raised." };
        Assert.Equal("PREVIEW_OUTDATED", (await Json(await Send(w.Reviewer, HttpMethod.Put, $"/api/v1/admin/pricing-rules/{w.Data.FixedService}",
            new { minPrice = 700, maxPrice = 900, expectedAffectedProviderCount = 0, reason }, serviceEtag, key: true))).GetProperty("code").GetString());
        var changed = await Json(await Send(w.Reviewer, HttpMethod.Put, $"/api/v1/admin/pricing-rules/{w.Data.FixedService}",
            new { minPrice = 700, maxPrice = 900, expectedAffectedProviderCount = 1, reason }, serviceEtag, key: true));
        Assert.Equal(1, changed.GetProperty("ratesMadeInactive").GetInt32());

        var profile = await Json(await Send(w.Account, HttpMethod.Get, "/api/v1/provider/profile"));
        Assert.Equal(1, profile.GetProperty("bookability").GetProperty("outOfRangeServiceCount").GetInt32());
        Assert.Contains("NoActiveRates", Reasons(profile));

        var services = await Send(w.Account, HttpMethod.Get, "/api/v1/provider/services");
        Assert.Equal("OutOfRange", (await Json(services)).GetProperty("items")[0].GetProperty("rateStatus").GetString());
        Assert.Equal("SERVICE_NOT_OFFERED", await FieldCode(await Send(w.Account, HttpMethod.Put, "/api/v1/provider/rates",
            new { rates = new[] { new { serviceId = w.Data.QuotationService, rate = 750 } } }, Etag(services))));
        Assert.Equal("RATE_OUT_OF_RANGE", (await Json(await Send(w.Account, HttpMethod.Put, "/api/v1/provider/rates",
            new { rates = new[] { new { serviceId = w.Data.FixedService, rate = 650 } } }, Etag(services)))).GetProperty("code").GetString());
        var fixedRate = await Json(await Send(w.Account, HttpMethod.Put, "/api/v1/provider/rates",
            new { rates = new[] { new { serviceId = w.Data.FixedService, rate = 750 } } }, Etag(services)));
        Assert.Equal("Active", fixedRate.GetProperty("items")[0].GetProperty("rateStatus").GetString());
    }

    // ---------- areas and hours ----------

    [DatabaseFact]
    public async Task Areas_new_wards_must_be_enabled_but_held_disabled_wards_may_stay()
    {
        var w = await ApprovedWorkerAsync();
        var areas = await Send(w.Account, HttpMethod.Get, "/api/v1/provider/areas");
        var body = await Json(areas);
        Assert.Equal("Test Metro", body.GetProperty("items")[0].GetProperty("municipalityName").GetString());

        Assert.Equal("AREA_NOT_ENABLED", await FieldCode(await Send(w.Account, HttpMethod.Put, "/api/v1/provider/areas",
            new { wardIds = new[] { w.Data.EnabledWard, w.Data.DisabledWard } }, Etag(areas))));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Send(w.Account, HttpMethod.Put, "/api/v1/provider/areas", new { wardIds = Array.Empty<int>() }, Etag(areas))).StatusCode);

        // The admin switches off a ward the worker already serves: the worker may keep it.
        await _factory.WithDbAsync(async db =>
        {
            (await db.Set<Ward>().SingleAsync(x => x.Id == w.Data.EnabledWard)).IsEnabled = false;
            await db.SaveChangesAsync();
        });
        var kept = await Json(await Send(w.Account, HttpMethod.Put, "/api/v1/provider/areas", new { wardIds = new[] { w.Data.EnabledWard, w.Data.SecondWard } }, Etag(areas)));
        Assert.Contains(kept.GetProperty("items")[0].GetProperty("wards").EnumerateArray(), x => !x.GetProperty("isEnabled").GetBoolean());
    }

    [DatabaseFact]
    public async Task Weekly_hours_can_be_emptied_and_edits_conflict_across_devices()
    {
        var w = await ApprovedWorkerAsync();
        var hours = await Send(w.Account, HttpMethod.Get, "/api/v1/provider/availability");
        Assert.Equal("Provider", (await Json(hours)).GetProperty("scope").GetString());

        Assert.Equal("RANGE_OVERLAP", await FieldCode(await Send(w.Account, HttpMethod.Put, "/api/v1/provider/availability",
            new { weekly = new[] { new { dayOfWeek = 1, ranges = new[] { new { start = "09:00", end = "12:00" }, new { start = "11:00", end = "13:00" } } } } }, Etag(hours))));
        var emptied = await Send(w.Account, HttpMethod.Put, "/api/v1/provider/availability", new { weekly = Array.Empty<object>() }, Etag(hours));
        Assert.Equal(HttpStatusCode.OK, emptied.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Send(w.Account, HttpMethod.Put, "/api/v1/provider/availability", new { weekly = Array.Empty<object>() }, Etag(hours))).StatusCode);
        Assert.Contains("NoHours", Reasons(await Json(await Send(w.Account, HttpMethod.Get, "/api/v1/provider/profile"))));
    }

    // ---------- days off ----------

    [DatabaseFact]
    public async Task Days_off_add_list_remove_and_re_add()
    {
        var w = await ApprovedWorkerAsync();
        var today = DateOnly.FromDateTime(_factory.Clock.UtcNow.UtcDateTime.AddMinutes(345));
        string D(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        var added = await Json(await Send(w.Account, HttpMethod.Post, "/api/v1/provider/days-off",
            new { fromDate = D(today.AddDays(5)), toDate = D(today.AddDays(6)), note = "Family wedding" }, key: true));
        Assert.Equal(2, added.GetProperty("items").GetArrayLength());
        Assert.Equal(0, added.GetProperty("overlappingBookingCount").GetInt32());
        Assert.Equal("RANGE_TOO_LONG", await FieldCode(await Send(w.Account, HttpMethod.Post, "/api/v1/provider/days-off",
            new { fromDate = D(today.AddDays(1)), toDate = D(today.AddDays(31)) }, key: true)));
        Assert.Equal("DATE_IN_PAST", await FieldCode(await Send(w.Account, HttpMethod.Post, "/api/v1/provider/days-off", new { fromDate = D(today.AddDays(-1)) }, key: true)));
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(w.Account, HttpMethod.Post, "/api/v1/provider/days-off", new { scope = "Company", fromDate = D(today.AddDays(3)) }, key: true)).StatusCode);

        var list = await Json(await Send(w.Account, HttpMethod.Get, "/api/v1/provider/days-off"));
        Assert.Equal(2, list.GetProperty("items").GetArrayLength());

        var firstId = list.GetProperty("items")[0].GetProperty("dayOffId").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await Send(w.Account, HttpMethod.Delete, $"/api/v1/provider/days-off/{firstId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(w.Account, HttpMethod.Delete, $"/api/v1/provider/days-off/{firstId}")).StatusCode);
        Assert.Single((await Json(await Send(w.Account, HttpMethod.Get, "/api/v1/provider/days-off"))).GetProperty("items").EnumerateArray());

        // The removed day is kept, hidden, and re-used when added again (D-048).
        var again = await Json(await Send(w.Account, HttpMethod.Post, "/api/v1/provider/days-off", new { fromDate = D(today.AddDays(5)) }, key: true));
        Assert.Equal(firstId, again.GetProperty("items")[0].GetProperty("dayOffId").GetGuid());
    }

    // ---------- companies and members ----------

    [DatabaseFact]
    public async Task Company_member_manages_only_own_hours_days_off_and_duty()
    {
        var data = await ProviderTestData.CreateAsync(_factory);
        var journey = new ProviderJourney(_factory, _client, data);
        var reviewer = await TestAccounts.StaffAsync(_factory, "kyc.review");
        var (owner, companyApp) = await journey.SubmittedCompanyAsync();
        await ApproveAsync(reviewer, companyApp);
        var admin = await TestAccounts.AddSessionAsync(_factory, owner, ClientApp.ProviderWeb, RoleId.CompanyAdmin);

        // A verified, assignable member (invitations arrive in step 3.5, so the membership is created directly here).
        var memberUser = await TestAccounts.CreateAsync(_factory, [RoleId.Customer, RoleId.CompanyMember]);
        await _factory.WithDbAsync(async db =>
        {
            var company = await db.Set<Provider>().SingleAsync(p => p.OwnerUserId == owner.UserId && p.Type == ProviderType.Company);
            db.Add(new WorkerProfile
            {
                UserId = memberUser.UserId, LegalFullName = "Mina Gurung", DateOfBirth = new DateOnly(1995, 1, 1), AddressText = "Patan",
                EmergencyContactName = "Ram", EmergencyContactPhone = "+9779851000001", IdVerifiedAtUtc = DateTime.UtcNow,
            });
            db.Add(new CompanyMember { CompanyProviderId = company.Id, UserId = memberUser.UserId, MemberRole = MemberRole.Member, JoinedAtUtc = DateTime.UtcNow, CanBeAssigned = true });
            await db.SaveChangesAsync();
        });
        var member = await TestAccounts.AddSessionAsync(_factory, memberUser, ClientApp.ProviderApp, RoleId.CompanyMember);
        var today = DateOnly.FromDateTime(_factory.Clock.UtcNow.UtcDateTime.AddMinutes(345));
        string D(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        // Hours: members can't touch company hours; without own hours they follow the company's.
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(member, HttpMethod.Get, "/api/v1/provider/availability?scope=Provider")).StatusCode);
        var own = await Send(member, HttpMethod.Get, "/api/v1/provider/availability");
        var ownBody = await Json(own);
        Assert.Equal("Self", ownBody.GetProperty("scope").GetString());
        Assert.True(ownBody.GetProperty("followsCompanyHours").GetBoolean());
        var set = await Json(await Send(member, HttpMethod.Put, "/api/v1/provider/availability",
            new { weekly = new[] { new { dayOfWeek = 3, ranges = new[] { new { start = "08:00", end = "12:00" } } } } }, Etag(own)));
        Assert.False(set.GetProperty("followsCompanyHours").GetBoolean());
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(member, HttpMethod.Get, "/api/v1/provider/profile")).StatusCode);

        // Days off: the member's own; company closed days only for the admin.
        Assert.Equal(HttpStatusCode.Created, (await Send(member, HttpMethod.Post, "/api/v1/provider/days-off", new { fromDate = D(today.AddDays(2)) }, key: true)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(member, HttpMethod.Post, "/api/v1/provider/days-off", new { scope = "Company", fromDate = D(today.AddDays(2)) }, key: true)).StatusCode);
        var closed = await Json(await Send(admin, HttpMethod.Post, "/api/v1/provider/days-off", new { scope = "Company", fromDate = D(today.AddDays(9)), note = "Dashain" }, key: true));
        var closedId = closed.GetProperty("items")[0].GetProperty("dayOffId").GetGuid();
        Assert.Single((await Json(await Send(admin, HttpMethod.Get, "/api/v1/provider/days-off?scope=Company"))).GetProperty("items").EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await Send(member, HttpMethod.Delete, $"/api/v1/provider/days-off/{closedId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(admin, HttpMethod.Delete, $"/api/v1/provider/days-off/{closedId}")).StatusCode);

        // Duty is per member.
        var duty = await Send(member, HttpMethod.Get, "/api/v1/provider/duty-status");
        Assert.Equal("Member", (await Json(duty)).GetProperty("scope").GetString());
        Assert.True((await Json(await Send(member, HttpMethod.Put, "/api/v1/provider/duty-status", new { isOnDuty = true }, Etag(duty)))).GetProperty("isOnDuty").GetBoolean());

        // The company admin (ID not verified as a person yet) is not assignable, so has no personal duty.
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(admin, HttpMethod.Get, "/api/v1/provider/duty-status")).StatusCode);
        var companyProfile = await Json(await Send(admin, HttpMethod.Get, "/api/v1/provider/profile"));
        Assert.Equal("Company", companyProfile.GetProperty("type").GetString());
        Assert.Equal(JsonValueKind.Null, companyProfile.GetProperty("isOnDuty").ValueKind);
    }

    // ---------- helpers ----------

    private async Task<Guid> AddFixedServiceAsync(ProviderTestData data, string name, decimal min, decimal max)
    {
        Guid id = default;
        await _factory.WithDbAsync(async db =>
        {
            var categoryId = await db.Set<Core.Catalog.Service>().Where(s => s.PublicId == data.FixedService).Select(s => s.CategoryId).SingleAsync();
            var service = new Core.Catalog.Service
            {
                CategoryId = categoryId, NameEn = name, NameNe = "नयाँ", BookingMode = Core.Catalog.BookingMode.FixedPrice,
                PriceBasis = Core.Catalog.PriceBasis.Fixed, MinPrice = min, MaxPrice = max, IsActive = true,
            };
            db.Add(service);
            await db.SaveChangesAsync();
            id = service.PublicId;
        });
        return id;
    }

    private async Task<string> ServiceEtagAsync(Guid serviceId) =>
        Convert.ToBase64String(await _factory.WithDbValueAsync(db => db.Set<Core.Catalog.Service>().Where(s => s.PublicId == serviceId).Select(s => s.RowVersion).SingleAsync()));

    private Task<HttpResponseMessage> Send(TestAccount account, HttpMethod method, string url, object? body = null, string? ifMatch = null, bool key = false) =>
        _client.SendAsync(account, method, url, body, idempotencyKey: key, ifMatch: ifMatch);

    private static string Etag(HttpResponseMessage response) => response.Headers.ETag!.Tag.Trim('"');

    private static List<string?> Reasons(JsonElement profile) =>
        profile.GetProperty("bookability").GetProperty("reasons").EnumerateArray().Select(r => r.GetString()).ToList();

    private static async Task<string?> FieldCode(HttpResponseMessage response)
    {
        var body = await Json(response);
        return body.TryGetProperty("errors", out var errors) ? errors.EnumerateObject().First().Value[0].GetString() : body.GetProperty("code").GetString();
    }

    private static Task<JsonElement> Json(HttpResponseMessage response) => ProviderJourney.Json(response);
}
