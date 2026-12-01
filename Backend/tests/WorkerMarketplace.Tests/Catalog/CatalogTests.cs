using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;

namespace WorkerMarketplace.Tests.Catalog;

/// <summary>
/// Catalog, pricing and commission end to end on the real SQL Server (API_AUTH §3, API_PAYMENTS_ADMIN_SUPPORT §6).
/// Each test runs in its own rolled-back transaction, so categories created here never reach the database.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class CatalogTests : IDisposable
{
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
    public async Task New_category_starts_inactive_and_duplicates_are_refused()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "catalog.manage");
        var name = Unique("Gardening");

        var created = await Post(admin, "/api/v1/admin/catalog/categories", new { nameEn = name, nameNe = (string?)null });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var body = await Json(created);
        Assert.False(body.GetProperty("isActive").GetBoolean());
        Assert.Equal("NEPALI_DESCRIPTION_MISSING", body.GetProperty("warnings")[0].GetString());
        Assert.NotNull(created.Headers.ETag);

        Assert.Equal(HttpStatusCode.Conflict, (await Post(admin, "/api/v1/admin/catalog/categories", new { nameEn = name })).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post(admin, "/api/v1/admin/catalog/categories", new { nameEn = "X" })).StatusCode);
        var noKey = await _client.SendAsync(admin, HttpMethod.Post, "/api/v1/admin/catalog/categories", new { nameEn = Unique("Y") });
        Assert.Equal((HttpStatusCode)428, noKey.StatusCode);
    }

    [DatabaseFact]
    public async Task Catalog_admin_needs_the_catalog_permission()
    {
        var other = await TestAccounts.StaffAsync(_factory, "kyc.review");
        var customer = await TestAccounts.CreateAsync(_factory, [Core.Identity.RoleId.Customer]);

        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(other, HttpMethod.Get, "/api/v1/admin/catalog/categories")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(customer, HttpMethod.Get, "/api/v1/admin/catalog/categories")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.SendAsync(null, HttpMethod.Get, "/api/v1/admin/catalog/categories")).StatusCode);
    }

    [DatabaseFact]
    public async Task Edits_need_the_current_ETag()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "catalog.manage");
        var category = await Json(await Post(admin, "/api/v1/admin/catalog/categories", new { nameEn = Unique("Roofing") }));
        var id = category.GetProperty("categoryPublicId").GetGuid();
        var etag = category.GetProperty("etag").GetString();
        var edit = new { nameEn = Unique("Roofing"), nameNe = "छाना" };

        Assert.Equal((HttpStatusCode)428, (await Put(admin, $"/api/v1/admin/catalog/categories/{id}", edit, ifMatch: null)).StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Put(admin, $"/api/v1/admin/catalog/categories/{id}", edit, ifMatch: "AAAAAAAAAAA=")).StatusCode);

        var ok = await Put(admin, $"/api/v1/admin/catalog/categories/{id}", edit, etag);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.NotEqual(etag, (await Json(ok)).GetProperty("etag").GetString());
        // The old ETag is now stale.
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Put(admin, $"/api/v1/admin/catalog/categories/{id}", edit, etag)).StatusCode);

        // Every change keeps history (temporal table) and an audit entry.
        await _factory.WithDbAsync(async db =>
        {
            // Read the history table itself: inside one test transaction both versions share a timestamp, and SQL Server
            // hides such zero-length periods from FOR SYSTEM_TIME queries (the row is still stored).
            var history = await db.Database.SqlQuery<int>(
                $"SELECT COUNT(*) AS [Value] FROM [cat].[ServiceCategoriesHistory] WHERE [PublicId] = {id}").SingleAsync();
            Assert.Equal(1, history);
            Assert.True(await db.Set<AuditLog>().AnyAsync(a => a.Action == "catalog.category.update" && a.EntityId == id.ToString()));
        });
    }

    [DatabaseFact]
    public async Task Activation_needs_a_Nepali_name_and_a_reason()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "catalog.manage");
        var category = await Json(await Post(admin, "/api/v1/admin/catalog/categories", new { nameEn = Unique("Tiling") }));
        var id = category.GetProperty("categoryPublicId").GetGuid();

        var blocked = await Post(admin, $"/api/v1/admin/catalog/categories/{id}/activate", Reason, category.GetProperty("etag").GetString());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, blocked.StatusCode);
        var blockedBody = await Json(blocked);
        Assert.Equal("ACTIVATION_BLOCKED", blockedBody.GetProperty("code").GetString());
        Assert.Equal("NEPALI_NAME_REQUIRED", blockedBody.GetProperty("errors").GetProperty("nameNe")[0].GetString());

        var etag = await RenameAsync(admin, id, category.GetProperty("etag").GetString()!, nameNe: "टायल");
        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await Post(admin, $"/api/v1/admin/catalog/categories/{id}/activate", new { reason = new { text = "short" } }, etag)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Post(admin, $"/api/v1/admin/catalog/categories/{id}/activate", Reason, etag)).StatusCode);

        var again = await Post(admin, $"/api/v1/admin/catalog/categories/{id}/activate", Reason, await CategoryETagAsync(admin, id));
        Assert.Equal("ALREADY_IN_STATE", (await Json(again)).GetProperty("code").GetString());

        // An active category can't lose its Nepali name.
        var clear = await Put(admin, $"/api/v1/admin/catalog/categories/{id}", new { nameEn = Unique("Tiling") }, await CategoryETagAsync(admin, id));
        Assert.Equal("NEPALI_NAME_REQUIRED", (await Json(clear)).GetProperty("code").GetString());
    }

    [DatabaseFact]
    public async Task Reorder_needs_every_category_once_and_shows_publicly()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "catalog.manage");
        var a = await CreateActiveCategoryAsync(admin, "Alpha");
        var b = await CreateActiveCategoryAsync(admin, "Beta");
        var list = await _client.SendAsync(admin, HttpMethod.Get, "/api/v1/admin/catalog/categories");
        var listETag = list.Headers.ETag!.Tag.Trim('"');
        var ids = (await Json(list)).GetProperty("items").EnumerateArray().Select(i => i.GetProperty("categoryPublicId").GetGuid()).ToList();

        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await Put(admin, "/api/v1/admin/catalog/categories/order", new { orderedIds = ids.Skip(1) }, listETag)).StatusCode);

        var reordered = ids.Where(i => i != b).Prepend(b).ToList(); // Beta first
        Assert.Equal(HttpStatusCode.OK, (await Put(admin, "/api/v1/admin/catalog/categories/order", new { orderedIds = reordered }, listETag)).StatusCode);

        var publicIds = (await Json(await _client.GetAsync(new Uri("/api/v1/catalog/categories", UriKind.Relative))))
            .GetProperty("items").EnumerateArray().Select(i => i.GetProperty("categoryId").GetGuid()).ToList();
        Assert.True(publicIds.IndexOf(b) < publicIds.IndexOf(a));
    }

    // ---------- admin: services, pricing ----------

    [DatabaseFact]
    public async Task Service_activation_rules()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "catalog.manage", "pricing.manage");
        var categoryEtag = "";
        var category = await Json(await Post(admin, "/api/v1/admin/catalog/categories", new { nameEn = Unique("Plastering"), nameNe = "प्लास्टर" }));
        var categoryId = category.GetProperty("categoryPublicId").GetGuid();
        categoryEtag = category.GetProperty("etag").GetString()!;

        // Per-hour needs minHours; per-unit needs a unit name.
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post(admin, "/api/v1/admin/catalog/services",
            new { categoryId, nameEn = "Hourly job", bookingMode = "FixedPrice", priceBasis = "PerHour" })).StatusCode);
        var service = await Json(await Post(admin, "/api/v1/admin/catalog/services", new
        {
            categoryId, nameEn = "Wall plaster (per room)", nameNe = "भित्ता प्लास्टर", bookingMode = "FixedPrice", priceBasis = "PerUnit",
            unitNameEn = "room", unitNameNe = "कोठा",
        }));
        var serviceId = service.GetProperty("servicePublicId").GetGuid();
        Assert.False(service.GetProperty("isActive").GetBoolean());
        Assert.Equal("PRICE_RANGE_REQUIRED", service.GetProperty("activationBlockedBy")[0].GetString());

        // No price range yet → blocked.
        var blocked = await Post(admin, $"/api/v1/admin/catalog/services/{serviceId}/activate", Reason, service.GetProperty("etag").GetString());
        Assert.Equal("PRICE_RANGE_REQUIRED", (await Json(blocked)).GetProperty("errors").GetProperty("minPrice")[0].GetString());

        // Prices are set by pricing staff only; the edit endpoint refuses price fields.
        var withPrice = await Put(admin, $"/api/v1/admin/catalog/services/{serviceId}", new
        {
            categoryId, nameEn = "Wall plaster (per room)", bookingMode = "FixedPrice", priceBasis = "PerUnit", unitNameEn = "room", minPrice = 100,
        }, service.GetProperty("etag").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, withPrice.StatusCode);

        var priced = await Put(admin, $"/api/v1/admin/pricing-rules/{serviceId}", new
        {
            minPrice = 1500, maxPrice = 3000, visitFee = 300, expectedAffectedProviderCount = 0, reason = new { text = "Initial price range for launch." },
        }, service.GetProperty("etag").GetString());
        Assert.Equal(HttpStatusCode.OK, priced.StatusCode);
        var serviceEtag = (await Json(priced)).GetProperty("etag").GetString();

        // Category still inactive → the service can't be activated.
        var inactiveCategory = await Post(admin, $"/api/v1/admin/catalog/services/{serviceId}/activate", Reason, serviceEtag);
        Assert.Equal("CATEGORY_INACTIVE", (await Json(inactiveCategory)).GetProperty("code").GetString());

        Assert.Equal(HttpStatusCode.OK, (await Post(admin, $"/api/v1/admin/catalog/categories/{categoryId}/activate", Reason, categoryEtag)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Post(admin, $"/api/v1/admin/catalog/services/{serviceId}/activate", Reason, serviceEtag)).StatusCode);

        // Public view in Nepali, with English fallback where Nepali is missing.
        var detail = await Json(await _client.SendAsync(null, HttpMethod.Get, $"/api/v1/catalog/services/{serviceId}", language: "ne"));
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
        var service = await Json(await Post(admin, "/api/v1/admin/catalog/services",
            new { categoryId, nameEn = "Kitchen renovation", nameNe = "भान्सा मर्मत", bookingMode = "Quotation" }));

        var activate = await Post(admin, $"/api/v1/admin/catalog/services/{service.GetProperty("servicePublicId").GetGuid()}/activate",
            Reason, service.GetProperty("etag").GetString());

        Assert.Equal(HttpStatusCode.OK, activate.StatusCode);
    }

    [DatabaseFact]
    public async Task Pricing_rules_need_the_pricing_permission_and_valid_ranges()
    {
        var catalogOnly = await TestAccounts.StaffAsync(_factory, "catalog.manage");
        var pricing = await TestAccounts.StaffAsync(_factory, "pricing.manage");
        var categoryId = await CreateActiveCategoryAsync(catalogOnly, "Welding");
        var service = await Json(await Post(catalogOnly, "/api/v1/admin/catalog/services",
            new { categoryId, nameEn = "Gate repair", bookingMode = "FixedPrice", priceBasis = "Fixed" }));
        var id = service.GetProperty("servicePublicId").GetGuid();
        var etag = service.GetProperty("etag").GetString();

        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(catalogOnly, HttpMethod.Get, "/api/v1/admin/pricing-rules")).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Put(pricing, $"/api/v1/admin/pricing-rules/{id}",
            new { minPrice = 900, maxPrice = 400, expectedAffectedProviderCount = 0, reason = Reason.reason }, etag)).StatusCode);

        var preview = await Json(await _client.SendAsync(pricing, HttpMethod.Post, $"/api/v1/admin/pricing-rules/{id}/preview",
            new { minPrice = 400, maxPrice = 900 }));
        Assert.Equal(0, preview.GetProperty("affectedProviderCount").GetInt32());

        var outdated = await Put(pricing, $"/api/v1/admin/pricing-rules/{id}",
            new { minPrice = 400, maxPrice = 900, expectedAffectedProviderCount = 2, reason = Reason.reason }, etag);
        Assert.Equal("PREVIEW_OUTDATED", (await Json(outdated)).GetProperty("code").GetString());

        Assert.Equal(HttpStatusCode.OK, (await Put(pricing, $"/api/v1/admin/pricing-rules/{id}",
            new { minPrice = 400, maxPrice = 900, expectedAffectedProviderCount = 0, reason = Reason.reason }, etag)).StatusCode);
    }

    [DatabaseFact]
    public async Task Commission_changes_are_new_rows_with_history()
    {
        var pricing = await TestAccounts.StaffAsync(_factory, "pricing.manage", "catalog.manage");
        var categoryId = await CreateActiveCategoryAsync(pricing, "Moving");

        var noPrecondition = await Post(pricing, "/api/v1/admin/commission-rules", new { categoryId, commissionPercent = 10, reason = Reason.reason });
        Assert.Equal((HttpStatusCode)428, noPrecondition.StatusCode);

        var first = await _client.SendAsync(pricing, HttpMethod.Post, "/api/v1/admin/commission-rules",
            new { categoryId, commissionPercent = 10, reason = Reason.reason }, idempotencyKey: true,
            headers: new Dictionary<string, string> { ["If-None-Match"] = "*" });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var current = (await Json(await _client.SendAsync(pricing, HttpMethod.Get, "/api/v1/admin/commission-rules")))
            .GetProperty("items").EnumerateArray().Single(i => i.GetProperty("categoryPublicId").GetGuid() == categoryId);
        Assert.Equal(10, current.GetProperty("commissionPercent").GetDecimal());

        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post(pricing, "/api/v1/admin/commission-rules",
            new { categoryId, commissionPercent = 101, reason = Reason.reason }, current.GetProperty("etag").GetString())).StatusCode);

        var second = await Post(pricing, "/api/v1/admin/commission-rules",
            new { categoryId, commissionPercent = 12.5, reason = Reason.reason }, current.GetProperty("etag").GetString());
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.Equal(10, (await Json(second)).GetProperty("previousPercent").GetDecimal());

        // The same old ETag is now stale.
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Post(pricing, "/api/v1/admin/commission-rules",
            new { categoryId, commissionPercent = 11, reason = Reason.reason }, current.GetProperty("etag").GetString())).StatusCode);

        var history = (await Json(await _client.SendAsync(pricing, HttpMethod.Get, $"/api/v1/admin/commission-rules/{categoryId}/history")))
            .GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(2, history.Count);
        Assert.Equal(12.5m, history[0].GetProperty("commissionPercent").GetDecimal());
        Assert.Equal(JsonValueKind.Null, history[0].GetProperty("effectiveToUtc").ValueKind);
        Assert.Equal(history[0].GetProperty("effectiveFromUtc").GetDateTime(), history[1].GetProperty("effectiveToUtc").GetDateTime());

        // Commission shows in the category list only for pricing staff.
        var catalogOnly = await TestAccounts.StaffAsync(_factory, "catalog.manage");
        var forCatalogOnly = (await Json(await _client.SendAsync(catalogOnly, HttpMethod.Get, "/api/v1/admin/catalog/categories")))
            .GetProperty("items").EnumerateArray().Single(i => i.GetProperty("categoryPublicId").GetGuid() == categoryId);
        Assert.False(forCatalogOnly.TryGetProperty("commissionPercent", out _));
    }

    // ---------- public catalog ----------

    [DatabaseFact]
    public async Task Public_catalog_shows_only_active_items()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "catalog.manage", "pricing.manage");
        var activeId = await CreateActiveCategoryAsync(admin, "Glazing");
        var hidden = await Json(await Post(admin, "/api/v1/admin/catalog/categories", new { nameEn = Unique("Hidden") }));
        var hiddenId = hidden.GetProperty("categoryPublicId").GetGuid();
        var quote = await CreateActiveServiceAsync(admin, activeId, "Window replacement", "Quotation");
        var inactive = await Json(await Post(admin, "/api/v1/admin/catalog/services",
            new { categoryId = activeId, nameEn = "Mirror fitting", bookingMode = "Quotation" }));

        var categories = (await Json(await _client.GetAsync(new Uri("/api/v1/catalog/categories", UriKind.Relative))))
            .GetProperty("items").EnumerateArray().Select(i => i.GetProperty("categoryId").GetGuid()).ToList();
        Assert.Contains(activeId, categories);
        Assert.DoesNotContain(hiddenId, categories);

        var services = await Json(await _client.GetAsync(new Uri($"/api/v1/catalog/categories/{activeId}/services", UriKind.Relative)));
        var serviceIds = services.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("serviceId").GetGuid()).ToList();
        Assert.Equal([quote], serviceIds);
        var fixedOnly = await Json(await _client.GetAsync(new Uri($"/api/v1/catalog/categories/{activeId}/services?bookingMode=FixedPrice", UriKind.Relative)));
        Assert.Empty(fixedOnly.GetProperty("items").EnumerateArray());

        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(new Uri($"/api/v1/catalog/categories/{hiddenId}/services", UriKind.Relative))).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.GetAsync(new Uri($"/api/v1/catalog/categories/{activeId}/services?bookingMode=Nope", UriKind.Relative))).StatusCode);

        var inactiveDetail = await Json(await _client.GetAsync(new Uri($"/api/v1/catalog/services/{inactive.GetProperty("servicePublicId").GetGuid()}", UriKind.Relative)));
        Assert.False(inactiveDetail.GetProperty("isActive").GetBoolean());
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(new Uri($"/api/v1/catalog/services/{Guid.NewGuid()}", UriKind.Relative))).StatusCode);
    }

    [DatabaseFact]
    public async Task Search_matches_English_and_Nepali()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "catalog.manage", "pricing.manage");
        var categoryId = await CreateActiveCategoryAsync(admin, "Waterworks");
        var tag = Guid.NewGuid().ToString("N")[..6];
        await CreateActiveServiceAsync(admin, categoryId, "Tap fix " + tag, "Quotation", nameNe: "धारा " + tag);
        await Post(admin, "/api/v1/admin/catalog/services", new { categoryId, nameEn = "Tap hidden " + tag, bookingMode = "Quotation" });

        var english = await Json(await _client.GetAsync(new Uri("/api/v1/catalog/search?q=tap%20fix%20" + tag, UriKind.Relative)));
        Assert.Single(english.GetProperty("services").EnumerateArray());
        var nepali = await Json(await _client.SendAsync(null, HttpMethod.Get, "/api/v1/catalog/search?q=" + Uri.EscapeDataString("धारा " + tag), language: "ne"));
        Assert.Equal("धारा " + tag, nepali.GetProperty("services")[0].GetProperty("name").GetString());
        var hiddenOnly = await Json(await _client.GetAsync(new Uri("/api/v1/catalog/search?q=hidden%20" + tag, UriKind.Relative)));
        Assert.Empty(hiddenOnly.GetProperty("services").EnumerateArray());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.GetAsync(new Uri("/api/v1/catalog/search?q=a", UriKind.Relative))).StatusCode);
    }

    // ---------- helpers ----------

    private static readonly dynamic Reason = new { reason = new { text = "Checked and approved by the owner." } };

    private static string Unique(string name) => name + " " + Guid.NewGuid().ToString("N")[..8];

    private Task<HttpResponseMessage> Post(TestAccount account, string url, object body, string? ifMatch = null) =>
        _client.SendAsync(account, HttpMethod.Post, url, body, idempotencyKey: true, ifMatch: ifMatch);

    private Task<HttpResponseMessage> Put(TestAccount account, string url, object body, string? ifMatch) =>
        _client.SendAsync(account, HttpMethod.Put, url, body, idempotencyKey: true, ifMatch: ifMatch);

    private async Task<string> CategoryETagAsync(TestAccount admin, Guid id) =>
        (await Json(await _client.SendAsync(admin, HttpMethod.Get, "/api/v1/admin/catalog/categories")))
            .GetProperty("items").EnumerateArray().Single(i => i.GetProperty("categoryPublicId").GetGuid() == id)
            .GetProperty("etag").GetString()!;

    private async Task<string> RenameAsync(TestAccount admin, Guid id, string etag, string nameNe)
    {
        var response = await Put(admin, $"/api/v1/admin/catalog/categories/{id}", new { nameEn = Unique("Renamed"), nameNe }, etag);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await Json(response)).GetProperty("etag").GetString()!;
    }

    private async Task<Guid> CreateActiveCategoryAsync(TestAccount admin, string name)
    {
        var category = await Json(await Post(admin, "/api/v1/admin/catalog/categories",
            new { nameEn = Unique(name), nameNe = "श्रेणी " + Guid.NewGuid().ToString("N")[..8] }));
        var id = category.GetProperty("categoryPublicId").GetGuid();
        var activate = await Post(admin, $"/api/v1/admin/catalog/categories/{id}/activate", Reason, category.GetProperty("etag").GetString());
        Assert.Equal(HttpStatusCode.OK, activate.StatusCode);
        return id;
    }

    private async Task<Guid> CreateActiveServiceAsync(TestAccount admin, Guid categoryId, string nameEn, string bookingMode,
        string? nameNe = null)
    {
        var service = await Json(await Post(admin, "/api/v1/admin/catalog/services",
            new { categoryId, nameEn, nameNe = nameNe ?? "सेवा " + Guid.NewGuid().ToString("N")[..6], bookingMode }));
        var id = service.GetProperty("servicePublicId").GetGuid();
        var activate = await Post(admin, $"/api/v1/admin/catalog/services/{id}/activate", Reason, service.GetProperty("etag").GetString());
        Assert.Equal(HttpStatusCode.OK, activate.StatusCode);
        return id;
    }

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
}
