using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;

namespace WorkerMarketplace.Tests.Catalog;

/// <summary>
/// Catalog, pricing and commission end to end on the real SQL Server.
/// Each test runs in its own rolled-back transaction, so categories created here never reach the database.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class CatalogTests : IDisposable
{
    private const string CategoriesUrl = "/api/v1/admin/catalog/categories";
    private const string ServicesUrl = "/api/v1/admin/catalog/services";
    private const string PricingRulesUrl = "/api/v1/admin/pricing-rules";
    private const string CommissionRulesUrl = "/api/v1/admin/commission-rules";

    private static readonly object ReasonText = new { text = "Checked and approved by the owner." };
    private static readonly object Reason = new { reason = ReasonText };

    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public CatalogTests()
    {
        _factory = new AuthApiFactory(DatabaseFactAttribute.ConnectionString ?? "Data Source=(none)");
        _client = _factory.CreateHttpsClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    // ---------- admin: categories ----------

    [DatabaseFact]
    public async Task New_category_starts_inactive_with_a_warning_about_the_missing_Nepali_name()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "catalog.manage");

        var created = await Post(admin, CategoriesUrl, new { nameEn = Unique("Gardening"), nameNe = (string?)null });

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var body = await Json(created);
        Assert.False(body.GetProperty("isActive").GetBoolean());
        Assert.Equal("NEPALI_DESCRIPTION_MISSING", body.GetProperty("warnings")[0].GetString());
        Assert.NotNull(created.Headers.ETag);
    }

    [DatabaseFact]
    public async Task Duplicate_short_or_unkeyed_new_categories_are_refused()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "catalog.manage");
        var name = Unique("Gardening");
        var first = await Post(admin, CategoriesUrl, new { nameEn = name });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var duplicate = await Post(admin, CategoriesUrl, new { nameEn = name });
        var tooShort = await Post(admin, CategoriesUrl, new { nameEn = "X" });
        var withoutKey = await _client.SendAsync(admin, HttpMethod.Post, CategoriesUrl, new { nameEn = Unique("Y") });

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, tooShort.StatusCode);
        Assert.Equal((HttpStatusCode)428, withoutKey.StatusCode);
    }

    [DatabaseFact]
    public async Task Catalog_admin_needs_the_catalog_permission()
    {
        var otherStaff = await TestAccounts.StaffAsync(_factory, "kyc.review");
        var customer = await TestAccounts.CreateAsync(_factory, [Core.Identity.RoleId.Customer]);

        var asOtherStaff = await _client.SendAsync(otherStaff, HttpMethod.Get, CategoriesUrl);
        var asCustomer = await _client.SendAsync(customer, HttpMethod.Get, CategoriesUrl);
        var signedOut = await _client.SendAsync(null, HttpMethod.Get, CategoriesUrl);

        Assert.Equal(HttpStatusCode.Forbidden, asOtherStaff.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, asCustomer.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, signedOut.StatusCode);
    }

    [DatabaseFact]
    public async Task Category_edit_needs_the_current_ETag()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "catalog.manage");
        var category = await Json(await Post(admin, CategoriesUrl, new { nameEn = Unique("Roofing") }));
        var id = category.GetProperty("categoryPublicId").GetGuid();
        var etag = category.GetProperty("etag").GetString();
        var edit = new { nameEn = Unique("Roofing"), nameNe = "छाना" };
        var url = $"{CategoriesUrl}/{id}";

        var withoutETag = await Put(admin, url, edit, ifMatch: null);
        var wrongETag = await Put(admin, url, edit, ifMatch: "AAAAAAAAAAA=");
        var accepted = await Put(admin, url, edit, etag);
        var staleETag = await Put(admin, url, edit, etag);

        Assert.Equal((HttpStatusCode)428, withoutETag.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, wrongETag.StatusCode);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        Assert.NotEqual(etag, (await Json(accepted)).GetProperty("etag").GetString());
        Assert.Equal(HttpStatusCode.PreconditionFailed, staleETag.StatusCode);
    }

    [DatabaseFact]
    public async Task Category_edit_keeps_history_and_an_audit_entry()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "catalog.manage");
        var category = await Json(await Post(admin, CategoriesUrl, new { nameEn = Unique("Roofing") }));
        var id = category.GetProperty("categoryPublicId").GetGuid();
        var etag = category.GetProperty("etag").GetString();
        var edit = new { nameEn = Unique("Roofing"), nameNe = "छाना" };

        var edited = await Put(admin, $"{CategoriesUrl}/{id}", edit, etag);

        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        await _factory.WithDbAsync(async db =>
        {
            // Read the history table itself: inside one test transaction both versions share a timestamp, and
            // SQL Server hides such zero-length periods from FOR SYSTEM_TIME queries (the row is still stored).
            var historyRows = await db.Database
                .SqlQuery<int>($"""
                    SELECT COUNT(*) AS [Value] FROM [cat].[ServiceCategoriesHistory] WHERE [PublicId] = {id}
                    """)
                .SingleAsync();
            var hasAuditEntry = await db.Set<AuditLog>()
                .AnyAsync(a => a.Action == "catalog.category.update" && a.EntityId == id.ToString());

            Assert.Equal(1, historyRows);
            Assert.True(hasAuditEntry);
        });
    }

    [DatabaseFact]
    public async Task Category_activation_is_blocked_without_a_Nepali_name()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "catalog.manage");
        var category = await Json(await Post(admin, CategoriesUrl, new { nameEn = Unique("Tiling") }));
        var id = category.GetProperty("categoryPublicId").GetGuid();
        var etag = category.GetProperty("etag").GetString();

        var blocked = await Post(admin, $"{CategoriesUrl}/{id}/activate", Reason, etag);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, blocked.StatusCode);
        var body = await Json(blocked);
        Assert.Equal("ACTIVATION_BLOCKED", body.GetProperty("code").GetString());
        Assert.Equal("NEPALI_NAME_REQUIRED", body.GetProperty("errors").GetProperty("nameNe")[0].GetString());
    }

    [DatabaseFact]
    public async Task Category_activation_needs_a_proper_reason_and_happens_once()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "catalog.manage");
        var category = await Json(await Post(admin, CategoriesUrl, new { nameEn = Unique("Tiling") }));
        var id = category.GetProperty("categoryPublicId").GetGuid();
        var etag = await RenameAsync(admin, id, category.GetProperty("etag").GetString()!, nameNe: "टायल");
        var activateUrl = $"{CategoriesUrl}/{id}/activate";

        var shortReason = await Post(admin, activateUrl, new { reason = new { text = "short" } }, etag);
        var activated = await Post(admin, activateUrl, Reason, etag);
        var again = await Post(admin, activateUrl, Reason, await CategoryETagAsync(admin, id));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, shortReason.StatusCode);
        Assert.Equal(HttpStatusCode.OK, activated.StatusCode);
        Assert.Equal("ALREADY_IN_STATE", (await Json(again)).GetProperty("code").GetString());
    }

    [DatabaseFact]
    public async Task Active_category_cannot_lose_its_Nepali_name()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "catalog.manage");
        var id = await CreateActiveCategoryAsync(admin, "Tiling");

        var cleared = await Put(admin, $"{CategoriesUrl}/{id}", new { nameEn = Unique("Tiling") },
            await CategoryETagAsync(admin, id));

        Assert.Equal("NEPALI_NAME_REQUIRED", (await Json(cleared)).GetProperty("code").GetString());
    }

    [DatabaseFact]
    public async Task Reorder_needs_every_category_once_and_shows_publicly()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "catalog.manage");
        var alpha = await CreateActiveCategoryAsync(admin, "Alpha");
        var beta = await CreateActiveCategoryAsync(admin, "Beta");
        var list = await _client.SendAsync(admin, HttpMethod.Get, CategoriesUrl);
        var listETag = list.Headers.ETag!.Tag.Trim('"');
        var ids = Items(await Json(list)).Select(i => i.GetProperty("categoryPublicId").GetGuid()).ToList();
        var betaFirst = ids.Where(i => i != beta).Prepend(beta).ToList();

        var missingOne = await Put(admin, $"{CategoriesUrl}/order", new { orderedIds = ids.Skip(1) }, listETag);
        var reordered = await Put(admin, $"{CategoriesUrl}/order", new { orderedIds = betaFirst }, listETag);
        var publicList = await Json(await GetAnonymousAsync("/api/v1/catalog/categories"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, missingOne.StatusCode);
        Assert.Equal(HttpStatusCode.OK, reordered.StatusCode);
        var publicIds = Items(publicList).Select(i => i.GetProperty("categoryId").GetGuid()).ToList();
        Assert.True(publicIds.IndexOf(beta) < publicIds.IndexOf(alpha));
    }

    // ---------- admin: services, pricing ----------

    [DatabaseFact]
    public async Task New_service_checks_its_price_basis_fields_and_starts_inactive()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "catalog.manage");
        var newCategory = new { nameEn = Unique("Plastering"), nameNe = "प्लास्टर" };
        var category = await Json(await Post(admin, CategoriesUrl, newCategory));
        var categoryId = category.GetProperty("categoryPublicId").GetGuid();

        // Per-hour needs minHours; per-unit needs a unit name.
        var hourlyWithoutMinHours = await Post(admin, ServicesUrl,
            new { categoryId, nameEn = "Hourly job", bookingMode = "FixedPrice", priceBasis = "PerHour" });
        var perUnit = await Json(await Post(admin, ServicesUrl, PerRoomService(categoryId)));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, hourlyWithoutMinHours.StatusCode);
        Assert.False(perUnit.GetProperty("isActive").GetBoolean());
        Assert.Equal("PRICE_RANGE_REQUIRED", perUnit.GetProperty("activationBlockedBy")[0].GetString());
    }

    [DatabaseFact]
    public async Task Fixed_price_service_activates_only_with_a_price_range_and_an_active_category()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "catalog.manage", "pricing.manage");
        var newCategory = new { nameEn = Unique("Plastering"), nameNe = "प्लास्टर" };
        var category = await Json(await Post(admin, CategoriesUrl, newCategory));
        var categoryId = category.GetProperty("categoryPublicId").GetGuid();
        var categoryEtag = category.GetProperty("etag").GetString()!;
        var service = await Json(await Post(admin, ServicesUrl, PerRoomService(categoryId)));
        var serviceId = service.GetProperty("servicePublicId").GetGuid();
        var serviceActivateUrl = $"{ServicesUrl}/{serviceId}/activate";

        var withoutPrice = await Post(admin, serviceActivateUrl, Reason, service.GetProperty("etag").GetString());
        Assert.Equal("PRICE_RANGE_REQUIRED",
            (await Json(withoutPrice)).GetProperty("errors").GetProperty("minPrice")[0].GetString());

        var priced = await Put(admin, $"{PricingRulesUrl}/{serviceId}", new
        {
            minPrice = 1500, maxPrice = 3000, visitFee = 300, expectedAffectedProviderCount = 0,
            reason = new { text = "Initial price range for launch." },
        }, service.GetProperty("etag").GetString());
        Assert.Equal(HttpStatusCode.OK, priced.StatusCode);
        var serviceEtag = (await Json(priced)).GetProperty("etag").GetString();

        var categoryStillInactive = await Post(admin, serviceActivateUrl, Reason, serviceEtag);
        Assert.Equal("CATEGORY_INACTIVE", (await Json(categoryStillInactive)).GetProperty("code").GetString());

        var categoryActivated = await Post(admin, $"{CategoriesUrl}/{categoryId}/activate", Reason, categoryEtag);
        var serviceActivated = await Post(admin, serviceActivateUrl, Reason, serviceEtag);

        Assert.Equal(HttpStatusCode.OK, categoryActivated.StatusCode);
        Assert.Equal(HttpStatusCode.OK, serviceActivated.StatusCode);
    }

    [DatabaseFact]
    public async Task Service_edit_refuses_price_fields()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "catalog.manage");
        var categoryId = await CreateActiveCategoryAsync(admin, "Plastering");
        var service = await Json(await Post(admin, ServicesUrl, PerRoomService(categoryId)));
        var serviceId = service.GetProperty("servicePublicId").GetGuid();

        // Prices are set by pricing staff only.
        var withPrice = await Put(admin, $"{ServicesUrl}/{serviceId}", new
        {
            categoryId, nameEn = "Wall plaster (per room)", bookingMode = "FixedPrice", priceBasis = "PerUnit",
            unitNameEn = "room", minPrice = 100,
        }, service.GetProperty("etag").GetString());

        Assert.Equal(HttpStatusCode.BadRequest, withPrice.StatusCode);
    }

    [DatabaseFact]
    public async Task Public_service_detail_uses_Nepali_names_and_shows_the_price()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "catalog.manage", "pricing.manage");
        var categoryId = await CreateActiveCategoryAsync(admin, "Plastering");
        var service = await Json(await Post(admin, ServicesUrl, PerRoomService(categoryId)));
        var serviceId = service.GetProperty("servicePublicId").GetGuid();
        var serviceEtag = await SetPriceRangeAsync(admin, serviceId, service.GetProperty("etag").GetString()!);
        var activated = await Post(admin, $"{ServicesUrl}/{serviceId}/activate", Reason, serviceEtag);
        Assert.Equal(HttpStatusCode.OK, activated.StatusCode);
        var detailUrl = $"/api/v1/catalog/services/{serviceId}";

        var response = await _client.SendAsync(null, HttpMethod.Get, detailUrl, language: "ne");

        var detail = await Json(response);
        Assert.Equal("भित्ता प्लास्टर", detail.GetProperty("name").GetString());
        Assert.Equal("कोठा", detail.GetProperty("unitName").GetString());
        Assert.Equal(1500, detail.GetProperty("minPrice").GetDecimal());
        Assert.True(detail.GetProperty("isActive").GetBoolean());
    }

    [DatabaseFact]
    public async Task Quotation_service_needs_no_price_range()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "catalog.manage");
        var categoryId = await CreateActiveCategoryAsync(admin, "Renovation");
        var service = await Json(await Post(admin, ServicesUrl,
            new { categoryId, nameEn = "Kitchen renovation", nameNe = "भान्सा मर्मत", bookingMode = "Quotation" }));
        var serviceId = service.GetProperty("servicePublicId").GetGuid();
        var etag = service.GetProperty("etag").GetString();

        var activate = await Post(admin, $"{ServicesUrl}/{serviceId}/activate", Reason, etag);

        Assert.Equal(HttpStatusCode.OK, activate.StatusCode);
    }

    [DatabaseFact]
    public async Task Pricing_rules_need_the_pricing_permission_and_valid_ranges()
    {
        var catalogOnly = await TestAccounts.StaffAsync(_factory, "catalog.manage");
        var pricing = await TestAccounts.StaffAsync(_factory, "pricing.manage");
        var categoryId = await CreateActiveCategoryAsync(catalogOnly, "Welding");
        var service = await Json(await Post(catalogOnly, ServicesUrl,
            new { categoryId, nameEn = "Gate repair", bookingMode = "FixedPrice", priceBasis = "Fixed" }));
        var id = service.GetProperty("servicePublicId").GetGuid();
        var etag = service.GetProperty("etag").GetString();
        var ruleUrl = $"{PricingRulesUrl}/{id}";

        var withoutPermission = await _client.SendAsync(catalogOnly, HttpMethod.Get, PricingRulesUrl);
        var minAboveMax = await Put(pricing, ruleUrl,
            new { minPrice = 900, maxPrice = 400, expectedAffectedProviderCount = 0, reason = ReasonText }, etag);
        var previewResponse = await _client.SendAsync(pricing, HttpMethod.Post, $"{ruleUrl}/preview",
            new { minPrice = 400, maxPrice = 900 });
        var wrongExpectedCount = await Put(pricing, ruleUrl,
            new { minPrice = 400, maxPrice = 900, expectedAffectedProviderCount = 2, reason = ReasonText }, etag);
        var accepted = await Put(pricing, ruleUrl,
            new { minPrice = 400, maxPrice = 900, expectedAffectedProviderCount = 0, reason = ReasonText }, etag);

        Assert.Equal(HttpStatusCode.Forbidden, withoutPermission.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, minAboveMax.StatusCode);
        Assert.Equal(0, (await Json(previewResponse)).GetProperty("affectedProviderCount").GetInt32());
        Assert.Equal("PREVIEW_OUTDATED", (await Json(wrongExpectedCount)).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
    }

    [DatabaseFact]
    public async Task First_commission_rule_needs_If_None_Match()
    {
        var pricing = await TestAccounts.StaffAsync(_factory, "pricing.manage", "catalog.manage");
        var categoryId = await CreateActiveCategoryAsync(pricing, "Moving");
        var rule = new { categoryId, commissionPercent = 10, reason = ReasonText };

        var withoutPrecondition = await Post(pricing, CommissionRulesUrl, rule);
        var withIfNoneMatch = await PostFirstCommissionAsync(pricing, rule);

        Assert.Equal((HttpStatusCode)428, withoutPrecondition.StatusCode);
        Assert.Equal(HttpStatusCode.Created, withIfNoneMatch.StatusCode);
    }

    [DatabaseFact]
    public async Task Commission_changes_are_new_rows_with_history()
    {
        var pricing = await TestAccounts.StaffAsync(_factory, "pricing.manage", "catalog.manage");
        var categoryId = await CreateActiveCategoryAsync(pricing, "Moving");
        var firstRule = new { categoryId, commissionPercent = 10, reason = ReasonText };
        var first = await PostFirstCommissionAsync(pricing, firstRule);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var current = await CommissionRowAsync(pricing, categoryId);
        var currentEtag = current.GetProperty("etag").GetString();

        var overHundred = await Post(pricing, CommissionRulesUrl,
            new { categoryId, commissionPercent = 101, reason = ReasonText }, currentEtag);
        var second = await Post(pricing, CommissionRulesUrl,
            new { categoryId, commissionPercent = 12.5, reason = ReasonText }, currentEtag);
        var withStaleETag = await Post(pricing, CommissionRulesUrl,
            new { categoryId, commissionPercent = 11, reason = ReasonText }, currentEtag);
        var historyUrl = $"{CommissionRulesUrl}/{categoryId}/history";
        var historyResponse = await _client.SendAsync(pricing, HttpMethod.Get, historyUrl);

        Assert.Equal(10, current.GetProperty("commissionPercent").GetDecimal());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, overHundred.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.Equal(10, (await Json(second)).GetProperty("previousPercent").GetDecimal());
        Assert.Equal(HttpStatusCode.PreconditionFailed, withStaleETag.StatusCode);
        var history = Items(await Json(historyResponse)).ToList();
        Assert.Equal(2, history.Count);
        Assert.Equal(12.5m, history[0].GetProperty("commissionPercent").GetDecimal());
        Assert.Equal(JsonValueKind.Null, history[0].GetProperty("effectiveToUtc").ValueKind);
        Assert.Equal(history[0].GetProperty("effectiveFromUtc").GetDateTime(),
            history[1].GetProperty("effectiveToUtc").GetDateTime());
    }

    [DatabaseFact]
    public async Task Commission_shows_in_the_category_list_only_for_pricing_staff()
    {
        var pricing = await TestAccounts.StaffAsync(_factory, "pricing.manage", "catalog.manage");
        var catalogOnly = await TestAccounts.StaffAsync(_factory, "catalog.manage");
        var categoryId = await CreateActiveCategoryAsync(pricing, "Moving");
        var firstRule = new { categoryId, commissionPercent = 10, reason = ReasonText };
        var first = await PostFirstCommissionAsync(pricing, firstRule);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var response = await _client.SendAsync(catalogOnly, HttpMethod.Get, CategoriesUrl);

        var row = Items(await Json(response)).Single(i => i.GetProperty("categoryPublicId").GetGuid() == categoryId);
        Assert.False(row.TryGetProperty("commissionPercent", out _));
    }

    // ---------- public catalog ----------

    [DatabaseFact]
    public async Task Public_category_list_shows_only_active_categories()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "catalog.manage");
        var activeId = await CreateActiveCategoryAsync(admin, "Glazing");
        var hidden = await Json(await Post(admin, CategoriesUrl, new { nameEn = Unique("Hidden") }));
        var hiddenId = hidden.GetProperty("categoryPublicId").GetGuid();

        var categoriesResponse = await GetAnonymousAsync("/api/v1/catalog/categories");
        var hiddenServices = await GetAnonymousAsync($"/api/v1/catalog/categories/{hiddenId}/services");

        var categories = Items(await Json(categoriesResponse))
            .Select(i => i.GetProperty("categoryId").GetGuid())
            .ToList();
        Assert.Contains(activeId, categories);
        Assert.DoesNotContain(hiddenId, categories);
        Assert.Equal(HttpStatusCode.NotFound, hiddenServices.StatusCode);
    }

    [DatabaseFact]
    public async Task Public_service_list_shows_only_active_services_and_filters_by_booking_mode()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "catalog.manage", "pricing.manage");
        var categoryId = await CreateActiveCategoryAsync(admin, "Glazing");
        var quotationService = await CreateActiveServiceAsync(admin, categoryId, "Window replacement", "Quotation");
        await Post(admin, ServicesUrl, new { categoryId, nameEn = "Mirror fitting", bookingMode = "Quotation" });
        var servicesUrl = $"/api/v1/catalog/categories/{categoryId}/services";

        var all = await Json(await GetAnonymousAsync(servicesUrl));
        var fixedOnly = await Json(await GetAnonymousAsync(servicesUrl + "?bookingMode=FixedPrice"));
        var badMode = await GetAnonymousAsync(servicesUrl + "?bookingMode=Nope");

        var serviceIds = Items(all).Select(i => i.GetProperty("serviceId").GetGuid()).ToList();
        Assert.Equal([quotationService], serviceIds);
        Assert.Empty(Items(fixedOnly));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badMode.StatusCode);
    }

    [DatabaseFact]
    public async Task Inactive_service_detail_is_shown_as_inactive_and_unknown_service_is_not_found()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "catalog.manage");
        var categoryId = await CreateActiveCategoryAsync(admin, "Glazing");
        var inactive = await Json(await Post(admin, ServicesUrl,
            new { categoryId, nameEn = "Mirror fitting", bookingMode = "Quotation" }));
        var inactiveId = inactive.GetProperty("servicePublicId").GetGuid();

        var inactiveDetail = await Json(await GetAnonymousAsync($"/api/v1/catalog/services/{inactiveId}"));
        var unknown = await GetAnonymousAsync($"/api/v1/catalog/services/{Guid.NewGuid()}");

        Assert.False(inactiveDetail.GetProperty("isActive").GetBoolean());
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [DatabaseFact]
    public async Task Search_matches_English_and_Nepali_and_skips_inactive_services()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "catalog.manage", "pricing.manage");
        var categoryId = await CreateActiveCategoryAsync(admin, "Waterworks");
        var tag = Guid.NewGuid().ToString("N")[..6];
        await CreateActiveServiceAsync(admin, categoryId, "Tap fix " + tag, "Quotation", nameNe: "धारा " + tag);
        await Post(admin, ServicesUrl, new { categoryId, nameEn = "Tap hidden " + tag, bookingMode = "Quotation" });
        var nepaliUrl = "/api/v1/catalog/search?q=" + Uri.EscapeDataString("धारा " + tag);

        var english = await Json(await GetAnonymousAsync("/api/v1/catalog/search?q=tap%20fix%20" + tag));
        var nepali = await Json(await _client.SendAsync(null, HttpMethod.Get, nepaliUrl, language: "ne"));
        var hiddenOnly = await Json(await GetAnonymousAsync("/api/v1/catalog/search?q=hidden%20" + tag));
        var tooShort = await GetAnonymousAsync("/api/v1/catalog/search?q=a");

        Assert.Single(english.GetProperty("services").EnumerateArray());
        Assert.Equal("धारा " + tag, nepali.GetProperty("services")[0].GetProperty("name").GetString());
        Assert.Empty(hiddenOnly.GetProperty("services").EnumerateArray());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, tooShort.StatusCode);
    }

    // ---------- helpers ----------

    private static string Unique(string name) => name + " " + Guid.NewGuid().ToString("N")[..8];

    private static object PerRoomService(Guid categoryId) => new
    {
        categoryId, nameEn = "Wall plaster (per room)", nameNe = "भित्ता प्लास्टर", bookingMode = "FixedPrice",
        priceBasis = "PerUnit", unitNameEn = "room", unitNameNe = "कोठा",
    };

    private static JsonElement.ArrayEnumerator Items(JsonElement body) => body.GetProperty("items").EnumerateArray();

    private Task<HttpResponseMessage> GetAnonymousAsync(string url) => _client.GetAsync(new Uri(url, UriKind.Relative));

    private Task<HttpResponseMessage> Post(TestAccount account, string url, object body, string? ifMatch = null) =>
        _client.SendAsync(account, HttpMethod.Post, url, body, idempotencyKey: true, ifMatch: ifMatch);

    private Task<HttpResponseMessage> Put(TestAccount account, string url, object body, string? ifMatch) =>
        _client.SendAsync(account, HttpMethod.Put, url, body, idempotencyKey: true, ifMatch: ifMatch);

    /// <summary>The first commission rule for a category is sent with If-None-Match: * (no row exists yet).</summary>
    private Task<HttpResponseMessage> PostFirstCommissionAsync(TestAccount account, object rule) =>
        _client.SendAsync(account, HttpMethod.Post, CommissionRulesUrl, rule, idempotencyKey: true,
            headers: new Dictionary<string, string> { ["If-None-Match"] = "*" });

    private async Task<JsonElement> CommissionRowAsync(TestAccount account, Guid categoryId)
    {
        var response = await _client.SendAsync(account, HttpMethod.Get, CommissionRulesUrl);
        return Items(await Json(response)).Single(i => i.GetProperty("categoryPublicId").GetGuid() == categoryId);
    }

    private async Task<string> CategoryETagAsync(TestAccount admin, Guid id)
    {
        var response = await _client.SendAsync(admin, HttpMethod.Get, CategoriesUrl);
        var row = Items(await Json(response)).Single(i => i.GetProperty("categoryPublicId").GetGuid() == id);
        return row.GetProperty("etag").GetString()!;
    }

    private async Task<string> RenameAsync(TestAccount admin, Guid id, string etag, string nameNe)
    {
        var response = await Put(admin, $"{CategoriesUrl}/{id}", new { nameEn = Unique("Renamed"), nameNe }, etag);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await Json(response)).GetProperty("etag").GetString()!;
    }

    private async Task<string> SetPriceRangeAsync(TestAccount pricing, Guid serviceId, string etag)
    {
        var response = await Put(pricing, $"{PricingRulesUrl}/{serviceId}", new
        {
            minPrice = 1500, maxPrice = 3000, visitFee = 300, expectedAffectedProviderCount = 0,
            reason = new { text = "Initial price range for launch." },
        }, etag);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await Json(response)).GetProperty("etag").GetString()!;
    }

    private async Task<Guid> CreateActiveCategoryAsync(TestAccount admin, string name)
    {
        var nameNe = "श्रेणी " + Guid.NewGuid().ToString("N")[..8];
        var category = await Json(await Post(admin, CategoriesUrl, new { nameEn = Unique(name), nameNe }));
        var id = category.GetProperty("categoryPublicId").GetGuid();
        var etag = category.GetProperty("etag").GetString();
        var activate = await Post(admin, $"{CategoriesUrl}/{id}/activate", Reason, etag);
        Assert.Equal(HttpStatusCode.OK, activate.StatusCode);
        return id;
    }

    private async Task<Guid> CreateActiveServiceAsync(TestAccount admin, Guid categoryId, string nameEn,
        string bookingMode, string? nameNe = null)
    {
        nameNe ??= "सेवा " + Guid.NewGuid().ToString("N")[..6];
        var service = await Json(await Post(admin, ServicesUrl, new { categoryId, nameEn, nameNe, bookingMode }));
        var id = service.GetProperty("servicePublicId").GetGuid();
        var etag = service.GetProperty("etag").GetString();
        var activate = await Post(admin, $"{ServicesUrl}/{id}/activate", Reason, etag);
        Assert.Equal(HttpStatusCode.OK, activate.StatusCode);
        return id;
    }

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
}
