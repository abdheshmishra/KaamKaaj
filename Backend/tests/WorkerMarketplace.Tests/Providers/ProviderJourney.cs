using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Tests.Files;
using WorkerMarketplace.Tests.Identity;

namespace WorkerMarketplace.Tests.Providers;

/// <summary>Drives a provider through sign-up over HTTP (shared by the review tests).</summary>
public sealed class ProviderJourney(AuthApiFactory factory, HttpClient client, ProviderTestData data)
{
    public async Task<(TestAccount User, Guid ApplicationId)> SubmittedIndividualAsync(string legalName = "Ram Bahadur Karki")
    {
        var user = await TestAccounts.CreateAsync(factory, [RoleId.Customer]);
        var id = await StartAsync(user, "Individual");
        var etag = await EtagAsync(user, id);
        etag = await StepAsync(user, id, "personal", Personal(legalName, await UploadAsync(user, TestImages.JpegWithGps(), "ProfilePhoto")), etag);
        etag = await StepAsync(user, id, "documents", await DocumentsAsync(user), etag);
        etag = await StepAsync(user, id, "services", new { services = new[] { new { serviceId = data.FixedService } }, experienceYears = 5 }, etag);
        etag = await StepAsync(user, id, "rates", new { rates = new[] { new { serviceId = data.FixedService, rate = 600 } } }, etag);
        etag = await StepAsync(user, id, "areas", new { wardIds = new[] { data.EnabledWard } }, etag);
        await StepAsync(user, id, "availability", new { weekly = new[] { new { dayOfWeek = 1, ranges = new[] { new { start = "09:00", end = "17:00" } } } } }, etag);
        await SubmitAsync(user, id);
        return (user, id);
    }

    public async Task<(TestAccount User, Guid ApplicationId)> SubmittedCompanyAsync()
    {
        var user = await TestAccounts.CreateAsync(factory, [RoleId.Customer]);
        var id = await StartAsync(user, "Company");
        var etag = await EtagAsync(user, id);
        etag = await StepAsync(user, id, "company", new
        {
            legalName = "Valley Plumbers Pvt. Ltd.", tradeName = "Valley Plumbers", registrationNo = "REG-" + Guid.NewGuid().ToString("N")[..8],
            panVatNo = "6" + Random.Shared.Next(10_000_000, 99_999_999).ToString(CultureInfo.InvariantCulture), officeAddressText = "Pulchowk",
            officeWardId = data.EnabledWard, contactPhone = "9801234567", representativeTitle = "Director",
        }, etag);
        etag = await StepAsync(user, id, "company-documents", new
        {
            registrationCertificateUploadId = await UploadAsync(user, TestImages.Pdf(), "KycDocument"),
            panVatCertificateUploadId = await UploadAsync(user, TestImages.Pdf(), "KycDocument"),
            authorityLetterUploadId = await UploadAsync(user, TestImages.Pdf(), "KycDocument"), consentGiven = true,
        }, etag);
        etag = await StepAsync(user, id, "services", new { services = new[] { new { serviceId = data.QuotationService } } }, etag);
        etag = await StepAsync(user, id, "rates", new { rates = Array.Empty<object>() }, etag);
        etag = await StepAsync(user, id, "areas", new { wardIds = new[] { data.EnabledWard } }, etag);
        await StepAsync(user, id, "availability", new { weekly = new[] { new { dayOfWeek = 2, ranges = new[] { new { start = "10:00", end = "16:00" } } } } }, etag);
        await SubmitAsync(user, id);
        return (user, id);
    }

    /// <summary>A person-only application (Member or IdChange): personal + documents, then submit.</summary>
    public async Task<Guid> SubmittedPersonAsync(TestAccount user, string type, string legalName)
    {
        var id = await StartAsync(user, type);
        var etag = await EtagAsync(user, id);
        etag = await StepAsync(user, id, "personal", Personal(legalName, null), etag);
        await StepAsync(user, id, "documents", await DocumentsAsync(user), etag);
        await SubmitAsync(user, id);
        return id;
    }

    public object Personal(string legalName, Guid? photo) => new
    {
        legalFullName = legalName, dateOfBirth = "1990-05-05", photoUploadId = photo, addressText = "Baneshwor", homeWardId = data.EnabledWard,
        emergencyContactName = "Gita", emergencyContactPhone = "9851000000",
    };

    public async Task<object> DocumentsAsync(TestAccount user) => new
    {
        idDocumentKind = "Citizenship", frontUploadId = await UploadAsync(user, TestImages.JpegWithGps(), "KycDocument"),
        backUploadId = await UploadAsync(user, TestImages.JpegWithGps(), "KycDocument"),
        selfieUploadId = await UploadAsync(user, TestImages.JpegWithGps(), "KycDocument"),
        documentNumber = "11-22-33-44", issueDistrictId = data.DistrictId, consentGiven = true,
    };

    public async Task<Guid> StartAsync(TestAccount user, string type)
    {
        var response = await client.SendAsync(user, HttpMethod.Post, "/api/v1/provider-applications", new { type }, idempotencyKey: true);
        await Ensure(response, HttpStatusCode.Created, "start");
        return (await Json(response)).GetProperty("applicationId").GetGuid();
    }

    public async Task<string> EtagAsync(TestAccount user, Guid id) =>
        (await client.SendAsync(user, HttpMethod.Get, $"/api/v1/provider-applications/{id}")).Headers.ETag!.Tag.Trim('"');

    public async Task<string> StepAsync(TestAccount user, Guid id, string step, object body, string etag)
    {
        var response = await client.SendAsync(user, HttpMethod.Put, $"/api/v1/provider-applications/{id}/{step}", body, ifMatch: etag);
        await Ensure(response, HttpStatusCode.OK, step);
        return response.Headers.ETag!.Tag.Trim('"');
    }

    public async Task SubmitAsync(TestAccount user, Guid id)
    {
        var response = await client.SendAsync(user, HttpMethod.Post, $"/api/v1/provider-applications/{id}/submit",
            new { providerAgreementVersion = "draft-1", confirmInformationTrue = true }, idempotencyKey: true);
        await Ensure(response, HttpStatusCode.OK, "submit");
    }

    public async Task<Guid> UploadAsync(TestAccount user, byte[] content, string purpose)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/uploads");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", user.AccessToken);
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        request.Content = new MultipartFormDataContent { { new ByteArrayContent(content), "file", "f.bin" }, { new StringContent(purpose), "purpose" } };
        var response = await client.SendAsync(request);
        await Ensure(response, HttpStatusCode.Created, "upload");
        return (await Json(response)).GetProperty("uploadId").GetGuid();
    }

    public static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    private static async Task Ensure(HttpResponseMessage response, HttpStatusCode expected, string what) =>
        Assert.True(response.StatusCode == expected, $"{what}: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
}
