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
    private const string ApplicationsUrl = "/api/v1/provider-applications";

    public async Task<(TestAccount User, Guid ApplicationId)> SubmittedIndividualAsync(
        string legalName = "Ram Bahadur Karki")
    {
        var user = await TestAccounts.CreateAsync(factory, [RoleId.Customer]);
        var applicationId = await StartAsync(user, "Individual");
        var etag = await EtagAsync(user, applicationId);

        var photo = await UploadAsync(user, TestImages.JpegWithGps(), "ProfilePhoto");
        etag = await StepAsync(user, applicationId, "personal", Personal(legalName, photo), etag);
        etag = await StepAsync(user, applicationId, "documents", await DocumentsAsync(user), etag);
        var services = new { services = new[] { new { serviceId = data.FixedService } }, experienceYears = 5 };
        etag = await StepAsync(user, applicationId, "services", services, etag);
        var rates = new { rates = new[] { new { serviceId = data.FixedService, rate = 600 } } };
        etag = await StepAsync(user, applicationId, "rates", rates, etag);
        etag = await StepAsync(user, applicationId, "areas", new { wardIds = new[] { data.EnabledWard } }, etag);
        await StepAsync(user, applicationId, "availability", OneDayWeek(1, "09:00", "17:00"), etag);

        await SubmitAsync(user, applicationId);
        return (user, applicationId);
    }

    public async Task<(TestAccount User, Guid ApplicationId)> SubmittedCompanyAsync()
    {
        var user = await TestAccounts.CreateAsync(factory, [RoleId.Customer]);
        var applicationId = await StartAsync(user, "Company");
        var etag = await EtagAsync(user, applicationId);

        var company = new
        {
            legalName = "Valley Plumbers Pvt. Ltd.",
            tradeName = "Valley Plumbers",
            registrationNo = "REG-" + Guid.NewGuid().ToString("N")[..8],
            panVatNo = "6" + Random.Shared.Next(10_000_000, 99_999_999).ToString(CultureInfo.InvariantCulture),
            officeAddressText = "Pulchowk",
            officeWardId = data.EnabledWard,
            contactPhone = "9801234567",
            representativeTitle = "Director",
        };
        etag = await StepAsync(user, applicationId, "company", company, etag);
        var companyDocuments = new
        {
            registrationCertificateUploadId = await UploadAsync(user, TestImages.Pdf(), "KycDocument"),
            panVatCertificateUploadId = await UploadAsync(user, TestImages.Pdf(), "KycDocument"),
            authorityLetterUploadId = await UploadAsync(user, TestImages.Pdf(), "KycDocument"),
            consentGiven = true,
        };
        etag = await StepAsync(user, applicationId, "company-documents", companyDocuments, etag);
        var services = new { services = new[] { new { serviceId = data.QuotationService } } };
        etag = await StepAsync(user, applicationId, "services", services, etag);
        etag = await StepAsync(user, applicationId, "rates", new { rates = Array.Empty<object>() }, etag);
        etag = await StepAsync(user, applicationId, "areas", new { wardIds = new[] { data.EnabledWard } }, etag);
        await StepAsync(user, applicationId, "availability", OneDayWeek(2, "10:00", "16:00"), etag);

        await SubmitAsync(user, applicationId);
        return (user, applicationId);
    }

    /// <summary>A person-only application (Member or IdChange): personal + documents, then submit.</summary>
    public async Task<Guid> SubmittedPersonAsync(TestAccount user, string type, string legalName)
    {
        var applicationId = await StartAsync(user, type);
        var etag = await EtagAsync(user, applicationId);
        etag = await StepAsync(user, applicationId, "personal", Personal(legalName, null), etag);
        await StepAsync(user, applicationId, "documents", await DocumentsAsync(user), etag);
        await SubmitAsync(user, applicationId);
        return applicationId;
    }

    public object Personal(string legalName, Guid? photo) => new
    {
        legalFullName = legalName,
        dateOfBirth = "1990-05-05",
        photoUploadId = photo,
        addressText = "Baneshwor",
        homeWardId = data.EnabledWard,
        emergencyContactName = "Gita",
        emergencyContactPhone = "9851000000",
    };

    public async Task<object> DocumentsAsync(TestAccount user) => new
    {
        idDocumentKind = "Citizenship",
        frontUploadId = await UploadAsync(user, TestImages.JpegWithGps(), "KycDocument"),
        backUploadId = await UploadAsync(user, TestImages.JpegWithGps(), "KycDocument"),
        selfieUploadId = await UploadAsync(user, TestImages.JpegWithGps(), "KycDocument"),
        documentNumber = "11-22-33-44",
        issueDistrictId = data.DistrictId,
        consentGiven = true,
    };

    public async Task<Guid> StartAsync(TestAccount user, string type)
    {
        var response = await client.SendAsync(user, HttpMethod.Post, ApplicationsUrl, new { type },
            idempotencyKey: true);
        await Ensure(response, HttpStatusCode.Created, "start");
        return (await Json(response)).GetProperty("applicationId").GetGuid();
    }

    public async Task<string> EtagAsync(TestAccount user, Guid id)
    {
        var response = await client.SendAsync(user, HttpMethod.Get, $"{ApplicationsUrl}/{id}");
        return response.Headers.ETag!.Tag.Trim('"');
    }

    public async Task<string> StepAsync(TestAccount user, Guid id, string step, object body, string etag)
    {
        var response = await client.SendAsync(user, HttpMethod.Put, $"{ApplicationsUrl}/{id}/{step}", body,
            ifMatch: etag);
        await Ensure(response, HttpStatusCode.OK, step);
        return response.Headers.ETag!.Tag.Trim('"');
    }

    public async Task SubmitAsync(TestAccount user, Guid id)
    {
        var response = await client.SendAsync(user, HttpMethod.Post, $"{ApplicationsUrl}/{id}/submit",
            new { providerAgreementVersion = "draft-1", confirmInformationTrue = true }, idempotencyKey: true);
        await Ensure(response, HttpStatusCode.OK, "submit");
    }

    public async Task<Guid> UploadAsync(TestAccount user, byte[] content, string purpose)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/uploads");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", user.AccessToken);
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        request.Content = new MultipartFormDataContent
        {
            { new ByteArrayContent(content), "file", "f.bin" },
            { new StringContent(purpose), "purpose" },
        };
        var response = await client.SendAsync(request);
        await Ensure(response, HttpStatusCode.Created, "upload");
        return (await Json(response)).GetProperty("uploadId").GetGuid();
    }

    public static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    /// <summary>Weekly hours with one time range on a single day of the week.</summary>
    private static object OneDayWeek(int dayOfWeek, string start, string end) => new
    {
        weekly = new[] { new { dayOfWeek, ranges = new[] { new { start, end } } } },
    };

    private static async Task Ensure(HttpResponseMessage response, HttpStatusCode expected, string what)
    {
        var details = $"{what}: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}";
        Assert.True(response.StatusCode == expected, details);
    }
}
