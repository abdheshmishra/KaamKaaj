using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;

namespace WorkerMarketplace.Tests.Files;

/// <summary>
/// Uploads, signed links, access rules, idempotency and category icons on the real SQL Server.
/// Each test runs in a rolled-back transaction; uploaded bytes go to a temporary folder deleted afterwards.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class FileFlowTests : IDisposable
{
    private const string CategoriesUrl = "/api/v1/admin/catalog/categories";

    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public FileFlowTests()
    {
        _factory = new AuthApiFactory(DatabaseFactAttribute.ConnectionString ?? "Data Source=(none)");
        _client = _factory.CreateHttpsClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [DatabaseFact]
    public async Task Photo_upload_is_accepted_as_a_clean_jpeg()
    {
        var customer = await TestAccounts.CreateAsync(_factory, [RoleId.Customer]);

        var upload = await UploadAsync(customer, TestImages.JpegWithGps(), "BookingPhoto", "IMG_0001.jpg");

        Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
        var body = await Json(upload);
        Assert.Equal("image/jpeg", body.GetProperty("contentType").GetString());
        Assert.Equal("Clean", body.GetProperty("scanStatus").GetString());
    }

    [DatabaseFact]
    public async Task Photo_is_served_privately_through_a_short_lived_link_without_location_data()
    {
        var customer = await TestAccounts.CreateAsync(_factory, [RoleId.Customer]);
        var fileId = await UploadIdAsync(customer, TestImages.JpegWithGps(), "BookingPhoto", "IMG_0001.jpg");

        var link = await Json(await _client.SendAsync(customer, HttpMethod.Get, ViewLinkUrl(fileId)));
        var content = await _client.GetAsync(new Uri(link.GetProperty("url").GetString()!));

        var now = _factory.Clock.UtcNow.UtcDateTime;
        Assert.InRange(link.GetProperty("expiresAtUtc").GetDateTime(), now.AddMinutes(4), now.AddMinutes(6));
        Assert.Equal(HttpStatusCode.OK, content.StatusCode);
        var bytes = await content.Content.ReadAsByteArrayAsync();
        Assert.False(TestImages.Contains(bytes, TestImages.Gps));
        Assert.True(TestImages.Contains(bytes, "IMAGEDATA"));
        Assert.Equal("image/jpeg", content.Content.Headers.ContentType?.MediaType);
        Assert.Contains("no-store", content.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
    }

    [DatabaseFact]
    public async Task Dispute_staff_may_open_job_evidence_and_it_is_logged_but_other_staff_and_users_may_not()
    {
        var customer = await TestAccounts.CreateAsync(_factory, [RoleId.Customer]);
        var stranger = await TestAccounts.CreateAsync(_factory, [RoleId.Customer]);
        var disputes = await TestAccounts.StaffAsync(_factory, "disputes.view");
        var catalog = await TestAccounts.StaffAsync(_factory, "catalog.manage");
        var fileId = await UploadIdAsync(customer, TestImages.JpegWithGps(), "BookingPhoto", "IMG_0001.jpg");

        var forDisputes = await _client.SendAsync(disputes, HttpMethod.Get, ViewLinkUrl(fileId));
        var forCatalog = await _client.SendAsync(catalog, HttpMethod.Get, ViewLinkUrl(fileId));
        var forStranger = await _client.SendAsync(stranger, HttpMethod.Get, ViewLinkUrl(fileId));
        var forOwner = await _client.SendAsync(customer, HttpMethod.Get, ViewLinkUrl(fileId));

        Assert.Equal(HttpStatusCode.OK, forDisputes.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, forCatalog.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, forStranger.StatusCode);
        Assert.Equal(HttpStatusCode.OK, forOwner.StatusCode);
        var views = await _factory.WithDbValueAsync(db => db.Set<AuditLog>().AsNoTracking()
            .Where(a => a.Action == "file.view-link" && a.EntityId == fileId.ToString()).Select(a => a.ActorUserId).ToListAsync());
        Assert.Equal([disputes.UserId], views.Cast<long>());
    }

    [DatabaseFact]
    public async Task Stored_photo_has_no_location_data_and_the_link_token_is_not_logged()
    {
        var customer = await TestAccounts.CreateAsync(_factory, [RoleId.Customer]);
        var fileId = await UploadIdAsync(customer, TestImages.JpegWithGps(), "BookingPhoto", "IMG_0001.jpg");

        var link = await Json(await _client.SendAsync(customer, HttpMethod.Get, ViewLinkUrl(fileId)));
        var linkUrl = new Uri(link.GetProperty("url").GetString()!);
        var content = await _client.GetAsync(linkUrl);

        Assert.Equal(HttpStatusCode.OK, content.StatusCode);
        var storedFile = Directory.GetFiles(_factory.FileRoot, "*", SearchOption.AllDirectories).Single();
        Assert.False(TestImages.Contains(await File.ReadAllBytesAsync(storedFile), TestImages.Gps));
        var token = linkUrl.Segments[^1];
        Assert.DoesNotContain(_factory.Logs.Lines, line => line.Contains(token, StringComparison.Ordinal));
    }

    [DatabaseFact]
    public async Task Too_large_upload_is_refused()
    {
        var customer = await TestAccounts.CreateAsync(_factory, [RoleId.Customer]);

        var tooBig = await UploadAsync(customer, TestImages.JpegOfSize(9 * 1024 * 1024), "BookingPhoto");

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, tooBig.StatusCode);
        Assert.Equal("FILE_TOO_LARGE", (await Json(tooBig)).GetProperty("code").GetString());
    }

    [DatabaseFact]
    public async Task Each_purpose_accepts_only_its_own_file_types()
    {
        var customer = await TestAccounts.CreateAsync(_factory, [RoleId.Customer]);

        var pdfAsPhoto = await UploadAsync(customer, TestImages.Pdf(), "BookingPhoto", "doc.pdf");
        var pdfAsDocument = await UploadAsync(customer, TestImages.Pdf(), "KycDocument", "pan.pdf");
        var renamedProgram = await UploadAsync(customer, TestImages.Executable(), "BookingPhoto", "photo.jpg",
            contentType: "image/jpeg");
        var selfieByCustomer = await UploadAsync(customer, TestImages.JpegWithGps(), "Selfie");
        var pngProfilePhoto = await UploadAsync(customer, TestImages.PngWithMetadata(), "ProfilePhoto", "me.png");
        var webpChatPhoto = await UploadAsync(customer, TestImages.WebPWithExif(), "ChatPhoto", "c.webp");

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, pdfAsPhoto.StatusCode);
        Assert.Equal(HttpStatusCode.Created, pdfAsDocument.StatusCode);
        Assert.Equal("UNSUPPORTED_FILE_TYPE", (await Json(renamedProgram)).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, selfieByCustomer.StatusCode);
        Assert.Equal(HttpStatusCode.Created, pngProfilePhoto.StatusCode);
        Assert.Equal(HttpStatusCode.Created, webpChatPhoto.StatusCode);
    }

    [DatabaseFact]
    public async Task Category_icons_are_uploaded_only_by_catalog_staff_and_uploads_need_sign_in()
    {
        var customer = await TestAccounts.CreateAsync(_factory, [RoleId.Customer]);

        var iconByCustomer = await UploadAsync(customer, TestImages.PngWithMetadata(), "CategoryIcon");
        var signedOut = await UploadAsync(null, TestImages.PngWithMetadata(), "BookingPhoto");

        Assert.Equal(HttpStatusCode.Forbidden, iconByCustomer.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, signedOut.StatusCode);
    }

    [DatabaseFact]
    public async Task Retried_upload_with_the_same_key_returns_the_same_file()
    {
        var customer = await TestAccounts.CreateAsync(_factory, [RoleId.Customer]);
        var key = Guid.NewGuid().ToString();
        var first = await Json(await UploadAsync(customer, TestImages.JpegWithGps(), "BookingPhoto", key: key));

        var retry = await UploadAsync(customer, TestImages.JpegWithGps(), "BookingPhoto", key: key);

        Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
        Assert.Equal(first.GetProperty("uploadId").GetGuid(), (await Json(retry)).GetProperty("uploadId").GetGuid());
        Assert.Single(Directory.GetFiles(_factory.FileRoot, "*", SearchOption.AllDirectories));
    }

    [DatabaseFact]
    public async Task Same_upload_key_with_a_different_file_is_refused_but_other_users_may_use_it()
    {
        var customer = await TestAccounts.CreateAsync(_factory, [RoleId.Customer]);
        var otherCustomer = await TestAccounts.CreateAsync(_factory, [RoleId.Customer]);
        var key = Guid.NewGuid().ToString();
        var first = await UploadAsync(customer, TestImages.JpegWithGps(), "BookingPhoto", key: key);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var differentFile = await UploadAsync(customer, TestImages.PngWithMetadata(), "BookingPhoto", key: key);
        var byOtherCustomer = await UploadAsync(otherCustomer, TestImages.JpegWithGps(), "BookingPhoto", key: key);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, differentFile.StatusCode);
        Assert.Equal("IDEMPOTENCY_KEY_REUSED", (await Json(differentFile)).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.Created, byOtherCustomer.StatusCode);
    }

    [DatabaseFact]
    public async Task Same_key_on_an_admin_create_does_not_create_twice()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "catalog.manage");
        var body = new { nameEn = "Idempotent " + Guid.NewGuid().ToString("N")[..8] };
        var headers = new Dictionary<string, string> { ["Idempotency-Key"] = Guid.NewGuid().ToString() };

        var first = await _client.SendAsync(admin, HttpMethod.Post, CategoriesUrl, body, headers: headers);
        var retry = await _client.SendAsync(admin, HttpMethod.Post, CategoriesUrl, body, headers: headers);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        // Not 409 DUPLICATE_NAME: the stored answer is replayed.
        Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
        var firstId = (await Json(first)).GetProperty("categoryPublicId").GetGuid();
        var retryId = (await Json(retry)).GetProperty("categoryPublicId").GetGuid();
        Assert.Equal(firstId, retryId);
        await _factory.WithDbAsync(async db =>
        {
            var storedAnswers = await db.Set<IdempotencyRecord>().CountAsync(r => r.UserId == admin.UserId);
            Assert.Equal(1, storedAnswers);
        });
    }

    [DatabaseFact]
    public async Task Infected_file_is_rejected_and_not_stored()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "catalog.manage");

        var upload = await Json(await UploadAsync(admin, TestImages.JpegWithEicar(), "CategoryIcon"));

        Assert.Equal("Rejected", upload.GetProperty("scanStatus").GetString());
        var storedFiles = Directory.Exists(_factory.FileRoot)
            ? Directory.GetFiles(_factory.FileRoot, "*", SearchOption.AllDirectories)
            : [];
        Assert.Empty(storedFiles);
    }

    [DatabaseFact]
    public async Task Infected_file_cannot_be_attached_or_viewed()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "catalog.manage");
        var fileId = await UploadIdAsync(admin, TestImages.JpegWithEicar(), "CategoryIcon");
        var category = new { nameEn = "Icon test " + Guid.NewGuid().ToString("N")[..6], iconUploadId = fileId };

        var attach = await _client.SendAsync(admin, HttpMethod.Post, CategoriesUrl, category, idempotencyKey: true);
        var viewLink = await _client.SendAsync(admin, HttpMethod.Get, ViewLinkUrl(fileId));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, attach.StatusCode);
        Assert.Equal("FILE_REJECTED", (await Json(attach)).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.NotFound, viewLink.StatusCode);
    }

    [DatabaseFact]
    public async Task Identity_documents_only_for_their_owner_and_verification_staff()
    {
        var owner = await TestAccounts.CreateAsync(_factory, [RoleId.Customer]);
        var stranger = await TestAccounts.CreateAsync(_factory, [RoleId.Customer]);
        var reviewer = await TestAccounts.StaffAsync(_factory, "kyc.review");
        var otherStaff = await TestAccounts.StaffAsync(_factory, "catalog.manage");
        var fileId = await UploadIdAsync(owner, TestImages.JpegWithGps(), "KycDocument", "citizenship.jpg");
        var url = ViewLinkUrl(fileId);

        var asOwner = await _client.SendAsync(owner, HttpMethod.Get, url);
        var asReviewer = await _client.SendAsync(reviewer, HttpMethod.Get, url);
        var asStranger = await _client.SendAsync(stranger, HttpMethod.Get, url);
        var asOtherStaff = await _client.SendAsync(otherStaff, HttpMethod.Get, url);
        var signedOut = await _client.SendAsync(null, HttpMethod.Get, url);

        Assert.Equal(HttpStatusCode.OK, asOwner.StatusCode);
        Assert.Equal(HttpStatusCode.OK, asReviewer.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, asStranger.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, asOtherStaff.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, signedOut.StatusCode);

        // Both successful links were audited, without any document content.
        await _factory.WithDbAsync(async db =>
        {
            var entries = await db.Set<AuditLog>()
                .Where(a => a.Action == "file.view-link" && a.EntityId == fileId.ToString())
                .ToListAsync();
            Assert.Equal(2, entries.Count);
            Assert.Contains(entries, e => e.ActorUserId == owner.UserId);
            Assert.Contains(entries, e => e.ActorUserId == reviewer.UserId);
        });
    }

    [DatabaseFact]
    public async Task Links_expire_and_cannot_be_forged()
    {
        var customer = await TestAccounts.CreateAsync(_factory, [RoleId.Customer]);
        var fileId = await UploadIdAsync(customer, TestImages.JpegWithGps(), "BookingPhoto");
        var link = await Json(await _client.SendAsync(customer, HttpMethod.Get, ViewLinkUrl(fileId)));
        var url = link.GetProperty("url").GetString()!;
        var forgedUrl = url[..^3] + (url[^3] == 'A' ? "B" : "A") + url[^2..];

        var forged = await _client.GetAsync(new Uri(forgedUrl));
        _factory.Clock.Advance(TimeSpan.FromMinutes(6));
        var expired = await _client.GetAsync(new Uri(url));

        Assert.Equal(HttpStatusCode.NotFound, forged.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, expired.StatusCode);
    }

    [DatabaseFact]
    public async Task Category_icon_shows_in_the_public_catalog_with_a_cacheable_link()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "catalog.manage");
        var iconId = await UploadIdAsync(admin, TestImages.PngWithMetadata(), "CategoryIcon", "icon.png");
        var created = await CreateCategoryWithIconAsync(admin, iconId);
        Assert.Equal(iconId, created.GetProperty("iconFileId").GetGuid());
        var categoryId = created.GetProperty("categoryPublicId").GetGuid();
        var activated = await _client.SendAsync(admin, HttpMethod.Post, $"{CategoriesUrl}/{categoryId}/activate",
            new { reason = new { text = "Ready to show with its icon." } }, idempotencyKey: true,
            ifMatch: created.GetProperty("etag").GetString());
        Assert.Equal(HttpStatusCode.OK, activated.StatusCode);

        var categories = await Json(await _client.GetAsync(new Uri("/api/v1/catalog/categories", UriKind.Relative)));
        var item = categories.GetProperty("items").EnumerateArray()
            .Single(i => i.GetProperty("categoryId").GetGuid() == categoryId);
        var link = item.GetProperty("icon");
        var download = await _client.GetAsync(new Uri(link.GetProperty("url").GetString()!));

        Assert.True(link.GetProperty("expiresAtUtc").GetDateTime() > _factory.Clock.UtcNow.UtcDateTime.AddHours(23));
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.True(download.Headers.CacheControl?.Public);
    }

    [DatabaseFact]
    public async Task Anyone_may_ask_for_a_link_to_a_public_category_icon()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "catalog.manage");
        var iconId = await UploadIdAsync(admin, TestImages.PngWithMetadata(), "CategoryIcon", "icon.png");
        var created = await CreateCategoryWithIconAsync(admin, iconId);
        Assert.Equal(iconId, created.GetProperty("iconFileId").GetGuid());

        var signedOut = await _client.SendAsync(null, HttpMethod.Get, ViewLinkUrl(iconId));

        Assert.Equal(HttpStatusCode.OK, signedOut.StatusCode);
    }

    // ---------- helpers ----------

    private static string ViewLinkUrl(Guid fileId) => $"/api/v1/files/{fileId}/view-link";

    private async Task<JsonElement> CreateCategoryWithIconAsync(TestAccount admin, Guid iconId)
    {
        var category = new
        {
            nameEn = "With icon " + Guid.NewGuid().ToString("N")[..6],
            nameNe = "आइकन " + Guid.NewGuid().ToString("N")[..6],
            iconUploadId = iconId,
        };
        var response = await _client.SendAsync(admin, HttpMethod.Post, CategoriesUrl, category, idempotencyKey: true);
        return await Json(response);
    }

    private async Task<Guid> UploadIdAsync(TestAccount account, byte[] content, string purpose,
        string fileName = "upload.bin")
    {
        var response = await UploadAsync(account, content, purpose, fileName);
        return (await Json(response)).GetProperty("uploadId").GetGuid();
    }

    private async Task<HttpResponseMessage> UploadAsync(TestAccount? account, byte[] content, string purpose,
        string fileName = "upload.bin", string contentType = "application/octet-stream", string? key = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/uploads");
        if (account is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", account.AccessToken);
        }

        request.Headers.Add("Idempotency-Key", key ?? Guid.NewGuid().ToString());
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(file, "file", fileName);
        form.Add(new StringContent(purpose), "purpose");
        request.Content = form;
        return await _client.SendAsync(request);
    }

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
}
