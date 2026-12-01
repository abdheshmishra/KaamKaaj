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
/// Uploads, signed links, access rules, idempotency and category icons on the real SQL Server (API_AUTH §5, API_CONTRACT §7,
/// §10). Each test runs in a rolled-back transaction; uploaded bytes go to a temporary folder deleted afterwards.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class FileFlowTests : IDisposable
{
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
    public async Task Photo_upload_is_stored_privately_without_location_data()
    {
        var customer = await TestAccounts.CreateAsync(_factory, [RoleId.Customer]);

        var upload = await UploadAsync(customer, TestImages.JpegWithGps(), "BookingPhoto", "IMG_0001.jpg");
        Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
        var body = await Json(upload);
        Assert.Equal("image/jpeg", body.GetProperty("contentType").GetString());
        Assert.Equal("Clean", body.GetProperty("scanStatus").GetString());

        var link = await Json(await _client.SendAsync(customer, HttpMethod.Get, $"/api/v1/files/{body.GetProperty("uploadId").GetGuid()}/view-link"));
        var expires = link.GetProperty("expiresAtUtc").GetDateTime();
        Assert.InRange(expires, _factory.Clock.UtcNow.UtcDateTime.AddMinutes(4), _factory.Clock.UtcNow.UtcDateTime.AddMinutes(6));

        var content = await _client.GetAsync(new Uri(link.GetProperty("url").GetString()!));
        Assert.Equal(HttpStatusCode.OK, content.StatusCode);
        var bytes = await content.Content.ReadAsByteArrayAsync();
        Assert.False(TestImages.Contains(bytes, TestImages.Gps));
        Assert.True(TestImages.Contains(bytes, "IMAGEDATA"));
        Assert.Equal("image/jpeg", content.Content.Headers.ContentType?.MediaType);
        Assert.Contains("no-store", content.Headers.CacheControl?.ToString(), StringComparison.Ordinal);

        // The bytes on disk have no location data either, and the signed link token never reaches the logs.
        var stored = Directory.GetFiles(_factory.FileRoot, "*", SearchOption.AllDirectories).Single();
        Assert.False(TestImages.Contains(await File.ReadAllBytesAsync(stored), TestImages.Gps));
        var token = new Uri(link.GetProperty("url").GetString()!).Segments[^1];
        Assert.DoesNotContain(_factory.Logs.Lines, l => l.Contains(token, StringComparison.Ordinal));
    }

    [DatabaseFact]
    public async Task Size_and_type_rules()
    {
        var customer = await TestAccounts.CreateAsync(_factory, [RoleId.Customer]);

        var tooBig = await UploadAsync(customer, TestImages.JpegOfSize(9 * 1024 * 1024), "BookingPhoto");
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, tooBig.StatusCode);
        Assert.Equal("FILE_TOO_LARGE", (await Json(tooBig)).GetProperty("code").GetString());

        var pdfAsPhoto = await UploadAsync(customer, TestImages.Pdf(), "BookingPhoto", "doc.pdf");
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, pdfAsPhoto.StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await UploadAsync(customer, TestImages.Pdf(), "KycDocument", "pan.pdf")).StatusCode);

        var renamedProgram = await UploadAsync(customer, TestImages.Executable(), "BookingPhoto", "photo.jpg", contentType: "image/jpeg");
        Assert.Equal("UNSUPPORTED_FILE_TYPE", (await Json(renamedProgram)).GetProperty("code").GetString());

        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await UploadAsync(customer, TestImages.JpegWithGps(), "Selfie")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await UploadAsync(customer, TestImages.PngWithMetadata(), "ProfilePhoto", "me.png")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await UploadAsync(customer, TestImages.WebPWithExif(), "ChatPhoto", "c.webp")).StatusCode);
    }

    [DatabaseFact]
    public async Task Category_icons_only_by_catalog_staff()
    {
        var customer = await TestAccounts.CreateAsync(_factory, [RoleId.Customer]);

        var response = await UploadAsync(customer, TestImages.PngWithMetadata(), "CategoryIcon");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await UploadAsync(null, TestImages.PngWithMetadata(), "BookingPhoto")).StatusCode);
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

        var different = await UploadAsync(customer, TestImages.PngWithMetadata(), "BookingPhoto", key: key);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, different.StatusCode);
        Assert.Equal("IDEMPOTENCY_KEY_REUSED", (await Json(different)).GetProperty("code").GetString());

        // Another user may use the same key value without clashing.
        var other = await TestAccounts.CreateAsync(_factory, [RoleId.Customer]);
        Assert.Equal(HttpStatusCode.Created, (await UploadAsync(other, TestImages.JpegWithGps(), "BookingPhoto", key: key)).StatusCode);
    }

    [DatabaseFact]
    public async Task Same_key_on_an_admin_create_does_not_create_twice()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "catalog.manage");
        var key = Guid.NewGuid().ToString();
        var body = new { nameEn = "Idempotent " + Guid.NewGuid().ToString("N")[..8] };
        var headers = new Dictionary<string, string> { ["Idempotency-Key"] = key };

        var first = await _client.SendAsync(admin, HttpMethod.Post, "/api/v1/admin/catalog/categories", body, headers: headers);
        var retry = await _client.SendAsync(admin, HttpMethod.Post, "/api/v1/admin/catalog/categories", body, headers: headers);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, retry.StatusCode); // not 409 DUPLICATE_NAME: the stored answer is replayed
        Assert.Equal((await Json(first)).GetProperty("categoryPublicId").GetGuid(), (await Json(retry)).GetProperty("categoryPublicId").GetGuid());
        await _factory.WithDbAsync(async db => Assert.Equal(1, await db.Set<IdempotencyRecord>().CountAsync(r => r.UserId == admin.UserId)));
    }

    [DatabaseFact]
    public async Task Infected_file_is_rejected_and_cannot_be_attached()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "catalog.manage");
        var upload = await Json(await UploadAsync(admin, TestImages.JpegWithEicar(), "CategoryIcon"));
        Assert.Equal("Rejected", upload.GetProperty("scanStatus").GetString());
        Assert.Empty(Directory.Exists(_factory.FileRoot) ? Directory.GetFiles(_factory.FileRoot, "*", SearchOption.AllDirectories) : []);

        var attach = await _client.SendAsync(admin, HttpMethod.Post, "/api/v1/admin/catalog/categories",
            new { nameEn = "Icon test " + Guid.NewGuid().ToString("N")[..6], iconUploadId = upload.GetProperty("uploadId").GetGuid() },
            idempotencyKey: true);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, attach.StatusCode);
        Assert.Equal("FILE_REJECTED", (await Json(attach)).GetProperty("code").GetString());

        Assert.Equal(HttpStatusCode.NotFound,
            (await _client.SendAsync(admin, HttpMethod.Get, $"/api/v1/files/{upload.GetProperty("uploadId").GetGuid()}/view-link")).StatusCode);
    }

    [DatabaseFact]
    public async Task Identity_documents_only_for_their_owner_and_verification_staff()
    {
        var owner = await TestAccounts.CreateAsync(_factory, [RoleId.Customer]);
        var stranger = await TestAccounts.CreateAsync(_factory, [RoleId.Customer]);
        var reviewer = await TestAccounts.StaffAsync(_factory, "kyc.review");
        var otherStaff = await TestAccounts.StaffAsync(_factory, "catalog.manage");
        var fileId = (await Json(await UploadAsync(owner, TestImages.JpegWithGps(), "KycDocument", "citizenship.jpg")))
            .GetProperty("uploadId").GetGuid();
        var url = $"/api/v1/files/{fileId}/view-link";

        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(owner, HttpMethod.Get, url)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(reviewer, HttpMethod.Get, url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(stranger, HttpMethod.Get, url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(otherStaff, HttpMethod.Get, url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(null, HttpMethod.Get, url)).StatusCode);

        // Both successful links were audited, without any document content.
        await _factory.WithDbAsync(async db =>
        {
            var entries = await db.Set<AuditLog>().Where(a => a.Action == "file.view-link" && a.EntityId == fileId.ToString()).ToListAsync();
            Assert.Equal(2, entries.Count);
            Assert.Contains(entries, e => e.ActorUserId == owner.UserId);
            Assert.Contains(entries, e => e.ActorUserId == reviewer.UserId);
        });
    }

    [DatabaseFact]
    public async Task Links_expire_and_cannot_be_forged()
    {
        var customer = await TestAccounts.CreateAsync(_factory, [RoleId.Customer]);
        var fileId = (await Json(await UploadAsync(customer, TestImages.JpegWithGps(), "BookingPhoto"))).GetProperty("uploadId").GetGuid();
        var url = (await Json(await _client.SendAsync(customer, HttpMethod.Get, $"/api/v1/files/{fileId}/view-link"))).GetProperty("url").GetString()!;

        var forged = url[..^3] + (url[^3] == 'A' ? "B" : "A") + url[^2..];
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(new Uri(forged))).StatusCode);

        _factory.Clock.Advance(TimeSpan.FromMinutes(6));
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(new Uri(url))).StatusCode);
    }

    [DatabaseFact]
    public async Task Category_icon_shows_in_the_public_catalog_with_a_cacheable_link()
    {
        var admin = await TestAccounts.StaffAsync(_factory, "catalog.manage");
        var icon = (await Json(await UploadAsync(admin, TestImages.PngWithMetadata(), "CategoryIcon", "icon.png"))).GetProperty("uploadId").GetGuid();
        var created = await Json(await _client.SendAsync(admin, HttpMethod.Post, "/api/v1/admin/catalog/categories",
            new { nameEn = "With icon " + Guid.NewGuid().ToString("N")[..6], nameNe = "आइकन " + Guid.NewGuid().ToString("N")[..6], iconUploadId = icon },
            idempotencyKey: true));
        Assert.Equal(icon, created.GetProperty("iconFileId").GetGuid());
        var categoryId = created.GetProperty("categoryPublicId").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(admin, HttpMethod.Post, $"/api/v1/admin/catalog/categories/{categoryId}/activate",
            new { reason = new { text = "Ready to show with its icon." } }, idempotencyKey: true, ifMatch: created.GetProperty("etag").GetString())).StatusCode);

        var item = (await Json(await _client.GetAsync(new Uri("/api/v1/catalog/categories", UriKind.Relative))))
            .GetProperty("items").EnumerateArray().Single(i => i.GetProperty("categoryId").GetGuid() == categoryId);
        var link = item.GetProperty("icon");
        Assert.True(link.GetProperty("expiresAtUtc").GetDateTime() > _factory.Clock.UtcNow.UtcDateTime.AddHours(23));

        var download = await _client.GetAsync(new Uri(link.GetProperty("url").GetString()!));
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.True(download.Headers.CacheControl?.Public);

        // Anyone may ask for a link to a public image.
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(null, HttpMethod.Get, $"/api/v1/files/{icon}/view-link")).StatusCode);
    }

    // ---------- helpers ----------

    private async Task<HttpResponseMessage> UploadAsync(TestAccount? account, byte[] content, string purpose, string fileName = "upload.bin",
        string contentType = "application/octet-stream", string? key = null)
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
