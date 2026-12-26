using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Core.Customers;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;

namespace WorkerMarketplace.Tests.Customers;

/// <summary>
/// Finishing a new account (name + terms → Active), editing the profile, and the starting reason lists.
/// Real SQL Server, rolled back.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class CustomerAccountTests : IDisposable
{
    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public CustomerAccountTests()
    {
        _factory = new AuthApiFactory(DatabaseFactAttribute.ConnectionString ?? "Data Source=(none)");
        _client = _factory.CreateHttpsClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    // ---------- finishing a new account ----------

    [DatabaseFact]
    public async Task A_new_customer_becomes_active_after_saving_a_name_and_accepting_the_terms()
    {
        var phone = AuthApiFactory.RandomPhone();
        var customer = await SignUpByPhoneAsync(phone);
        var userId = await _factory.WithDbValueAsync(db =>
            db.Set<User>().Where(u => u.PhoneNumber == "+977" + phone).Select(u => u.Id).SingleAsync());
        var hasCustomerProfile = await _factory.WithDbValueAsync(db =>
            db.Set<CustomerProfile>().AnyAsync(p => p.UserId == userId));
        var termsBefore = (await MeAsync(customer)).GetProperty("terms");

        var profile = await Send(customer, HttpMethod.Get, "/api/v1/me/profile");
        var named = await Send(customer, HttpMethod.Put, "/api/v1/me/profile",
            ProfileBody("Sita Shrestha"), ifMatch: Etag(profile));
        var accepted = await Send(customer, HttpMethod.Post, "/api/v1/me/terms-acceptances",
            TermsBody(termsBefore), key: true);

        Assert.True(hasCustomerProfile);
        Assert.True(termsBefore.GetProperty("acceptanceRequired").GetBoolean());
        Assert.Equal("PendingProfile", (await Json(named)).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Created, accepted.StatusCode);
        var acceptedBody = await Json(accepted);
        Assert.Equal("Active", acceptedBody.GetProperty("status").GetString());
        Assert.True(acceptedBody.GetProperty("profileComplete").GetBoolean());
        Assert.False((await MeAsync(customer)).GetProperty("terms").GetProperty("acceptanceRequired").GetBoolean());
    }

    [DatabaseFact]
    public async Task Terms_first_then_the_name_also_finishes_the_account()
    {
        var customer = await TestAccounts.CreateAsync(_factory, [RoleId.Customer], UserStatus.PendingProfile);
        var terms = (await MeAsync(customer)).GetProperty("terms");

        var accepted = await Json(await Send(customer, HttpMethod.Post, "/api/v1/me/terms-acceptances",
            TermsBody(terms), key: true));
        var profile = await Send(customer, HttpMethod.Get, "/api/v1/me/profile");
        var named = await Json(await Send(customer, HttpMethod.Put, "/api/v1/me/profile",
            ProfileBody("Ram Thapa"), ifMatch: Etag(profile)));

        Assert.Equal("PendingProfile", accepted.GetProperty("status").GetString());
        Assert.Equal("Active", named.GetProperty("status").GetString());
    }

    [DatabaseFact]
    public async Task Old_terms_versions_and_a_missing_age_confirmation_are_refused()
    {
        var customer = await TestAccounts.CreateAsync(_factory, [RoleId.Customer], UserStatus.PendingProfile);
        var oldVersion = new
        {
            acceptances = new[] { new { documentType = "Terms", documentVersion = "2000.1" } },
            ageConfirmed18 = true,
        };
        var noAge = new
        {
            acceptances = new[] { new { documentType = "Terms", documentVersion = "2000.1" } },
            ageConfirmed18 = false,
        };
        var providerAgreement = new
        {
            acceptances = new[] { new { documentType = "ProviderAgreement", documentVersion = "draft-1" } },
            ageConfirmed18 = true,
        };

        var outdated = await Send(customer, HttpMethod.Post, "/api/v1/me/terms-acceptances", oldVersion, key: true);
        var ageMissing = await Send(customer, HttpMethod.Post, "/api/v1/me/terms-acceptances", noAge, key: true);
        var wrongDocument = await Send(customer, HttpMethod.Post, "/api/v1/me/terms-acceptances", providerAgreement,
            key: true);

        Assert.Equal(HttpStatusCode.Conflict, outdated.StatusCode);
        Assert.Equal("TERMS_VERSION_OUTDATED", await FieldCode(outdated));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, ageMissing.StatusCode);
        Assert.Equal("REQUIRED", await FieldCode(ageMissing));
        Assert.Equal("INVALID_VALUE", await FieldCode(wrongDocument));
    }

    [DatabaseFact]
    public async Task Accepting_again_adds_new_rows_and_never_changes_old_ones()
    {
        var customer = await TestAccounts.CreateAsync(_factory, [RoleId.Customer], fullName: "Gita Rai");
        var terms = (await MeAsync(customer)).GetProperty("terms");

        await Send(customer, HttpMethod.Post, "/api/v1/me/terms-acceptances", TermsBody(terms), key: true);
        await Send(customer, HttpMethod.Post, "/api/v1/me/terms-acceptances", TermsBody(terms), key: true);

        var rows = await _factory.WithDbValueAsync(db =>
            db.Set<TermsAcceptance>().CountAsync(t => t.UserId == customer.UserId));
        Assert.Equal(4, rows);
    }

    // ---------- profile ----------

    [DatabaseFact]
    public async Task Profile_changes_are_saved_and_a_stale_copy_is_refused()
    {
        var customer = await TestAccounts.CreateAsync(_factory, [RoleId.Customer], fullName: "Old Name");
        var profile = await Send(customer, HttpMethod.Get, "/api/v1/me/profile");
        var firstEtag = Etag(profile);
        var body = new { fullName = "Hari Thapa", email = "hari.t@example.com", preferredLanguage = "ne" };

        var saved = await Send(customer, HttpMethod.Put, "/api/v1/me/profile", body, ifMatch: firstEtag);
        var stale = await Send(customer, HttpMethod.Put, "/api/v1/me/profile", body, ifMatch: firstEtag);

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var savedBody = await Json(saved);
        Assert.Equal("Hari Thapa", savedBody.GetProperty("fullName").GetString());
        Assert.Equal("hari.t@example.com", savedBody.GetProperty("email").GetString());
        Assert.Equal("ne", savedBody.GetProperty("preferredLanguage").GetString());
        Assert.NotEqual(firstEtag, Etag(saved));
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
    }

    [DatabaseFact]
    public async Task Profile_rules_name_length_language_email_taken_and_unknown_photo()
    {
        var other = await TestAccounts.CreateAsync(_factory, [RoleId.Customer], fullName: "Other");
        await _factory.WithDbAsync(async db =>
        {
            (await db.Set<User>().SingleAsync(u => u.Id == other.UserId)).Email = "taken@example.com";
            await db.SaveChangesAsync();
        });
        var customer = await TestAccounts.CreateAsync(_factory, [RoleId.Customer], fullName: "Me");
        var etag = Etag(await Send(customer, HttpMethod.Get, "/api/v1/me/profile"));

        var empty = await PutProfile(customer, etag, new { fullName = "", preferredLanguage = "en" });
        var tooLong = await PutProfile(customer, etag,
            new { fullName = new string('a', 151), preferredLanguage = "en" });
        var french = await PutProfile(customer, etag, new { fullName = "Sita", preferredLanguage = "fr" });
        var taken = await PutProfile(customer, etag,
            new { fullName = "Sita", email = "taken@example.com", preferredLanguage = "en" });
        var badPhoto = await PutProfile(customer, etag,
            new { fullName = "Sita", preferredLanguage = "en", photoUploadId = Guid.NewGuid() });

        Assert.Equal("REQUIRED", await FieldCode(empty));
        Assert.Equal("MAX_LENGTH", await FieldCode(tooLong));
        Assert.Equal("INVALID_VALUE", await FieldCode(french));
        Assert.Equal(HttpStatusCode.Conflict, taken.StatusCode);
        Assert.Equal("EMAIL_ALREADY_USED", await FieldCode(taken));
        Assert.Equal("UPLOAD_INVALID", await FieldCode(badPhoto));
    }

    // ---------- reason lists ----------

    [DatabaseFact]
    public async Task The_reason_lists_from_the_design_are_seeded_and_other_always_needs_text()
    {
        var reasons = await _factory.WithDbValueAsync(db => db.Set<ReasonCode>().AsNoTracking().ToListAsync());

        var perList = reasons.GroupBy(r => r.ListCode).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal(6, perList[ReasonLists.CustomerCancel]);
        Assert.Equal(5, perList[ReasonLists.ProviderReject]);
        Assert.Equal(5, perList[ReasonLists.ProviderCancel]);
        Assert.Equal(8, perList[ReasonLists.ProblemReport]);
        Assert.Equal(4, perList[ReasonLists.ContactSupport]);
        Assert.Equal(7, perList[ReasonLists.KycDecision]);
        Assert.All(reasons.Where(r => r.Code == "other"), r => Assert.True(r.RequiresText));
        Assert.All(reasons.Where(r => r.Code != "other"), r => Assert.False(r.RequiresText));
        Assert.All(reasons, r => Assert.Null(r.LabelNe));
    }

    // ---------- helpers ----------

    /// <summary>The real sign-up: send-otp and verify-otp for a new 10-digit phone number.</summary>
    private async Task<TestAccount> SignUpByPhoneAsync(string phone)
    {
        var sent = await _client.PostAsJsonAsync("/api/v1/auth/send-otp", new { purpose = "Login", phone });
        Assert.Equal(HttpStatusCode.Accepted, sent.StatusCode);
        var verified = await _client.PostAsJsonAsync("/api/v1/auth/verify-otp", new
        {
            purpose = "Login", phone, code = _factory.WhatsApp.LastCodeFor(phone), app = "CustomerApp",
            deviceName = "Test phone", platform = "android",
        });
        var body = await Json(verified);
        return new TestAccount(0, Guid.Empty, Guid.Empty, body.GetProperty("accessToken").GetString()!, "");
    }

    private async Task<JsonElement> MeAsync(TestAccount account) =>
        await Json(await Send(account, HttpMethod.Get, "/api/v1/auth/me"));

    /// <summary>Accepts the current Terms and Privacy versions that /auth/me asks for.</summary>
    private static object TermsBody(JsonElement terms)
    {
        var versions = terms.GetProperty("requiredVersions");
        return new
        {
            acceptances = new[]
            {
                new { documentType = "Terms", documentVersion = versions.GetProperty("Terms").GetString() },
                new { documentType = "Privacy", documentVersion = versions.GetProperty("Privacy").GetString() },
            },
            ageConfirmed18 = true,
        };
    }

    private static object ProfileBody(string fullName) => new { fullName, preferredLanguage = "en" };

    private Task<HttpResponseMessage> PutProfile(TestAccount account, string etag, object body) =>
        Send(account, HttpMethod.Put, "/api/v1/me/profile", body, ifMatch: etag);

    private Task<HttpResponseMessage> Send(TestAccount account, HttpMethod method, string url, object? body = null,
        string? ifMatch = null, bool key = false) =>
        _client.SendAsync(account, method, url, body, idempotencyKey: key, ifMatch: ifMatch);

    private static string Etag(HttpResponseMessage response) => response.Headers.ETag!.Tag.Trim('"');

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    /// <summary>The first field error code, or the top-level code when there are no field errors.</summary>
    private static async Task<string?> FieldCode(HttpResponseMessage response)
    {
        var body = await Json(response);
        return body.TryGetProperty("errors", out var errors)
            ? errors.EnumerateObject().First().Value[0].GetString()
            : body.GetProperty("code").GetString();
    }
}
