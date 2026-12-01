using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;

namespace WorkerMarketplace.Tests.Providers;

/// <summary>
/// Verification queue, decisions, approval effects, badges and the provider access rules on the real SQL Server
/// (API_PAYMENTS_ADMIN_SUPPORT §5). Each test is one rolled-back transaction.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class KycReviewTests : IDisposable
{
    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public KycReviewTests()
    {
        _factory = new AuthApiFactory(DatabaseFactAttribute.ConnectionString ?? "Data Source=(none)");
        _client = _factory.CreateHttpsClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private async Task<(ProviderJourney Journey, ProviderTestData Data, TestAccount Reviewer)> SetupAsync()
    {
        var data = await ProviderTestData.CreateAsync(_factory);
        return (new ProviderJourney(_factory, _client, data), data, await TestAccounts.StaffAsync(_factory, "kyc.review"));
    }

    // ---------- queue, search, detail ----------

    [DatabaseFact]
    public async Task Queue_and_search_for_verification_staff_only()
    {
        var (journey, _, reviewer) = await SetupAsync();
        var (user, id) = await journey.SubmittedIndividualAsync("Sabin Shrestha Queue");

        var queue = await Json(await Get(reviewer, "/api/v1/admin/kyc-applications?type=Individual&status=Submitted"));
        var item = queue.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("applicationPublicId").GetGuid() == id);
        Assert.Equal("Sabin Shrestha Queue", item.GetProperty("applicantName").GetString());
        Assert.Matches("^9[78]XX-XXX-[0-9]{3}$", item.GetProperty("phoneMasked").GetString());
        Assert.Equal(3, item.GetProperty("documentCount").GetInt32());
        Assert.False(item.TryGetProperty("dateOfBirth", out _));

        var phone = await _factory.WithDbValueAsync(db => db.Set<User>().Where(u => u.Id == user.UserId).Select(u => u.PhoneNumber!).SingleAsync());
        foreach (var q in new[] { phone[^4..], "Queue" })
        {
            var found = await Json(await _client.SendAsync(reviewer, HttpMethod.Post, "/api/v1/admin/kyc-applications/search", new { q }));
            Assert.Contains(found.GetProperty("items").EnumerateArray(), i => i.GetProperty("applicationPublicId").GetGuid() == id);
        }

        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.SendAsync(reviewer, HttpMethod.Post, "/api/v1/admin/kyc-applications/search", new { q = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Get(reviewer, "/api/v1/admin/kyc-applications?status=Lost")).StatusCode);
        Assert.Equal("DATE_RANGE_INVALID", (await Json(await Get(reviewer, "/api/v1/admin/kyc-applications?from=2026-12-10&to=2026-12-01"))).GetProperty("code").GetString());
        var catalogStaff = await TestAccounts.StaffAsync(_factory, "catalog.manage");
        Assert.Equal(HttpStatusCode.Forbidden, (await Get(catalogStaff, "/api/v1/admin/kyc-applications")).StatusCode);
        Assert.DoesNotContain(_factory.Logs.Lines, l => l.Contains(phone[^4..] + "\"", StringComparison.Ordinal) && l.Contains("search", StringComparison.Ordinal));
    }

    [DatabaseFact]
    public async Task Detail_shows_what_to_check_and_is_audited()
    {
        var (journey, _, reviewer) = await SetupAsync();
        var (_, id) = await journey.SubmittedIndividualAsync();

        var detail = await Json(await Get(reviewer, $"/api/v1/admin/kyc-applications/{id}"));

        Assert.Equal("Ram Bahadur Karki", detail.GetProperty("applicant").GetProperty("legalFullName").GetString());
        Assert.False(detail.GetProperty("applicant").GetProperty("under18").GetBoolean());
        Assert.Empty(detail.GetProperty("missingSlots").EnumerateArray());
        Assert.Equal(3, detail.GetProperty("documents").GetArrayLength());
        Assert.Equal("Tap repair (test)", detail.GetProperty("services")[0].GetProperty("service").GetString());
        Assert.Equal("Test Metro, Ward 1", detail.GetProperty("serviceAreas")[0].GetString());
        Assert.Equal(["startReview"], detail.GetProperty("allowedActions").EnumerateArray().Select(a => a.GetString()));
        await _factory.WithDbAsync(async db =>
            Assert.True(await db.Set<AuditLog>().AnyAsync(a => a.Action == "kyc.view" && a.EntityId == id.ToString() && a.ActorUserId == reviewer.UserId)));
        Assert.Equal(HttpStatusCode.NotFound, (await Get(reviewer, $"/api/v1/admin/kyc-applications/{Guid.NewGuid()}")).StatusCode);
    }

    // ---------- start review and checks ----------

    [DatabaseFact]
    public async Task Only_one_reviewer_can_take_an_application()
    {
        var (journey, _, reviewer) = await SetupAsync();
        var other = await TestAccounts.StaffAsync(_factory, "kyc.review");
        var (user, id) = await journey.SubmittedIndividualAsync();

        Assert.Equal(HttpStatusCode.Conflict, (await Post(reviewer, $"/api/v1/admin/kyc-applications/{id}/checks", new { checkCode = "age-18", passed = true })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Post(reviewer, $"/api/v1/admin/kyc-applications/{id}/start-review", new { })).StatusCode);
        var second = await Json(await Post(other, $"/api/v1/admin/kyc-applications/{id}/start-review", new { }));
        Assert.Equal("INVALID_STATE_TRANSITION", second.GetProperty("code").GetString());
        Assert.Equal("UnderReview", second.GetProperty("currentStatus").GetString());

        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post(reviewer, $"/api/v1/admin/kyc-applications/{id}/checks", new { checkCode = "made-up", passed = true })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Post(reviewer, $"/api/v1/admin/kyc-applications/{id}/checks", new { checkCode = "selfie-match", passed = true, note = "Face matches." })).StatusCode);
        await _factory.WithDbAsync(async db =>
            Assert.Equal(ProviderStatus.UnderReview, (await db.Set<Provider>().SingleAsync(p => p.OwnerUserId == user.UserId)).Status));
    }

    // ---------- approve ----------

    [DatabaseFact]
    public async Task Approval_makes_the_worker_a_bookable_provider_with_labels()
    {
        var (journey, _, reviewer) = await SetupAsync();
        var (user, id) = await journey.SubmittedIndividualAsync();
        var asWorker = await TestAccounts.AddSessionAsync(_factory, user, ClientApp.ProviderApp, RoleId.IndividualWorker);
        Assert.Equal("PROVIDER_NOT_APPROVED", await CodeAsync(asWorker, "/api/v1/test-policy/provider"));

        await Post(reviewer, $"/api/v1/admin/kyc-applications/{id}/start-review", new { });
        Assert.Equal(HttpStatusCode.PreconditionFailed, (await Post(reviewer, $"/api/v1/admin/kyc-applications/{id}/approve", new { }, "AAAAAAAAAAA=")).StatusCode);
        var approved = await Json(await Post(reviewer, $"/api/v1/admin/kyc-applications/{id}/approve", new { note = "All clear." }, await EtagAsync(reviewer, id)));
        Assert.Equal("Approved", approved.GetProperty("status").GetString());
        Assert.Contains("IdVerified", approved.GetProperty("badgesGranted").EnumerateArray().Select(b => b.GetString()));

        await _factory.WithDbAsync(async db =>
        {
            var provider = await db.Set<Provider>().SingleAsync(p => p.OwnerUserId == user.UserId);
            Assert.Equal(ProviderStatus.Approved, provider.Status);
            Assert.NotNull(provider.ApprovedAtUtc);
            Assert.NotNull((await db.Set<WorkerProfile>().SingleAsync(w => w.UserId == user.UserId)).IdVerifiedAtUtc);
            Assert.True(await db.Set<KycDocument>().AllAsync(d => d.OwnerUserId != user.UserId || d.ReviewStatus == KycReviewStatus.Accepted));
        });

        // The provider-only access rule now lets them in.
        Assert.Equal(HttpStatusCode.OK, (await Get(asWorker, "/api/v1/test-policy/provider")).StatusCode);
        Assert.Equal("INVALID_STATE_TRANSITION", (await Json(await Post(reviewer, $"/api/v1/admin/kyc-applications/{id}/approve", new { }, await EtagAsync(reviewer, id)))).GetProperty("code").GetString());
    }

    [DatabaseFact]
    public async Task Approval_refuses_missing_documents_and_under_18()
    {
        var (journey, _, reviewer) = await SetupAsync();
        var (user, id) = await journey.SubmittedIndividualAsync();
        await Post(reviewer, $"/api/v1/admin/kyc-applications/{id}/start-review", new { });
        await _factory.WithDbAsync(async db =>
        {
            var selfie = await db.Set<KycDocument>().SingleAsync(d => d.OwnerUserId == user.UserId && d.DocumentType == KycDocumentType.Selfie);
            selfie.IsActive = false;
            await db.SaveChangesAsync();
        });
        var missing = await Json(await Post(reviewer, $"/api/v1/admin/kyc-applications/{id}/approve", new { }, await EtagAsync(reviewer, id)));
        Assert.Equal("KYC_DOCUMENTS_MISSING", missing.GetProperty("code").GetString());
        Assert.Equal("Selfie", missing.GetProperty("errors").GetProperty("documents")[0].GetString());

        await _factory.WithDbAsync(async db =>
        {
            (await db.Set<KycDocument>().SingleAsync(d => d.OwnerUserId == user.UserId && d.DocumentType == KycDocumentType.Selfie)).IsActive = true;
            (await db.Set<WorkerProfile>().SingleAsync(w => w.UserId == user.UserId)).DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-17);
            await db.SaveChangesAsync();
        });
        var young = await Json(await Post(reviewer, $"/api/v1/admin/kyc-applications/{id}/approve", new { }, await EtagAsync(reviewer, id)));
        Assert.Equal("APPLICANT_UNDER_18", young.GetProperty("code").GetString());
    }

    // ---------- reject and request changes ----------

    [DatabaseFact]
    public async Task Rejection_sets_the_30_day_wait_and_tells_the_applicant_why()
    {
        var (journey, _, reviewer) = await SetupAsync();
        var (user, id) = await journey.SubmittedIndividualAsync();
        await Post(reviewer, $"/api/v1/admin/kyc-applications/{id}/start-review", new { });
        var etag = await EtagAsync(reviewer, id);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post(reviewer, $"/api/v1/admin/kyc-applications/{id}/reject", new { reason = new { text = "short" } }, etag)).StatusCode);
        var rejected = await Json(await Post(reviewer, $"/api/v1/admin/kyc-applications/{id}/reject",
            new { reason = new { code = "selfie-mismatch", text = "The selfie does not match the citizenship photo." } }, etag));
        Assert.Equal("Rejected", rejected.GetProperty("status").GetString());
        var wait = rejected.GetProperty("reapplyAllowedAfterUtc").GetDateTime() - _factory.Clock.UtcNow.UtcDateTime;
        Assert.InRange(wait.TotalDays, 29.99, 30.01);

        var view = await Json(await _client.SendAsync(user, HttpMethod.Get, $"/api/v1/provider-applications/{id}"));
        Assert.Equal("The selfie does not match the citizenship photo.", view.GetProperty("decision").GetProperty("note").GetString());
        Assert.False(view.GetProperty("decision").TryGetProperty("reviewer", out _));
        await _factory.WithDbAsync(async db =>
            Assert.Equal(ProviderStatus.Rejected, (await db.Set<Provider>().SingleAsync(p => p.OwnerUserId == user.UserId)).Status));
    }

    [DatabaseFact]
    public async Task Request_changes_returns_it_to_the_applicant()
    {
        var (journey, _, reviewer) = await SetupAsync();
        var (user, id) = await journey.SubmittedIndividualAsync();
        await Post(reviewer, $"/api/v1/admin/kyc-applications/{id}/start-review", new { });

        var result = await Json(await Post(reviewer, $"/api/v1/admin/kyc-applications/{id}/request-changes",
            new { reason = new { code = "document-unreadable", text = "The back of your citizenship is blurred. Please upload a clearer photo." } },
            await EtagAsync(reviewer, id)));

        Assert.Equal("ChangesRequested", result.GetProperty("status").GetString());
        var view = await Json(await _client.SendAsync(user, HttpMethod.Get, $"/api/v1/provider-applications/{id}"));
        Assert.Equal("ChangesRequested", view.GetProperty("status").GetString());
        Assert.StartsWith("The back of your citizenship", view.GetProperty("decision").GetProperty("note").GetString(), StringComparison.Ordinal);
    }

    // ---------- companies and members ----------

    [DatabaseFact]
    public async Task Company_approval_gives_business_label_and_admin_becomes_assignable_after_own_id_check()
    {
        var (journey, _, reviewer) = await SetupAsync();
        var (owner, companyApp) = await journey.SubmittedCompanyAsync();
        await Post(reviewer, $"/api/v1/admin/kyc-applications/{companyApp}/start-review", new { });
        var approved = await Json(await Post(reviewer, $"/api/v1/admin/kyc-applications/{companyApp}/approve", new { }, await EtagAsync(reviewer, companyApp)));
        Assert.Equal(["BusinessVerified"], approved.GetProperty("badgesGranted").EnumerateArray().Select(b => b.GetString()));

        var asAdmin = await TestAccounts.AddSessionAsync(_factory, owner, ClientApp.ProviderWeb, RoleId.CompanyAdmin);
        Assert.Equal(HttpStatusCode.OK, (await Get(asAdmin, "/api/v1/test-policy/provider")).StatusCode);
        await _factory.WithDbAsync(async db => Assert.False((await db.Set<CompanyMember>().SingleAsync(m => m.UserId == owner.UserId)).CanBeAssigned));

        // The admin's own ID check ("Verify my ID", FR-COM-016) makes them assignable.
        var memberApp = await journey.SubmittedPersonAsync(owner, "Member", "Bikash Adhikari");
        var queue = await Json(await Get(reviewer, "/api/v1/admin/kyc-applications?type=Member"));
        Assert.True(queue.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("applicationPublicId").GetGuid() == memberApp).GetProperty("isCompanyAdminIdCheck").GetBoolean());
        await Post(reviewer, $"/api/v1/admin/kyc-applications/{memberApp}/start-review", new { });
        Assert.Equal(HttpStatusCode.OK, (await Post(reviewer, $"/api/v1/admin/kyc-applications/{memberApp}/approve", new { }, await EtagAsync(reviewer, memberApp))).StatusCode);
        await _factory.WithDbAsync(async db =>
        {
            Assert.True((await db.Set<CompanyMember>().SingleAsync(m => m.UserId == owner.UserId)).CanBeAssigned);
            Assert.NotNull((await db.Set<WorkerProfile>().SingleAsync(w => w.UserId == owner.UserId)).IdVerifiedAtUtc);
        });
    }

    [DatabaseFact]
    public async Task Id_change_pauses_bookability_until_approved_then_applies_the_new_name()
    {
        var (journey, _, reviewer) = await SetupAsync();
        var (user, first) = await journey.SubmittedIndividualAsync("Hari Prasad Thapa");
        await Post(reviewer, $"/api/v1/admin/kyc-applications/{first}/start-review", new { });
        await Post(reviewer, $"/api/v1/admin/kyc-applications/{first}/approve", new { }, await EtagAsync(reviewer, first));
        var asWorker = await TestAccounts.AddSessionAsync(_factory, user, ClientApp.ProviderApp, RoleId.IndividualWorker);
        Assert.Equal(HttpStatusCode.OK, (await Get(asWorker, "/api/v1/test-policy/provider")).StatusCode);

        var change = await journey.SubmittedPersonAsync(user, "IdChange", "Hari Prasad Thapa Magar");
        _factory.Services.GetRequiredService<API.Identity.IUserAccessCache>().Forget(user.PublicId);
        Assert.Equal("PROVIDER_NOT_APPROVED", await CodeAsync(asWorker, "/api/v1/test-policy/provider")); // new ID waiting for review

        var detail = await Json(await Get(reviewer, $"/api/v1/admin/kyc-applications/{change}"));
        Assert.Contains(detail.GetProperty("rereviewDiff").EnumerateArray(), d => d.GetProperty("field").GetString() == "legalFullName");
        await Post(reviewer, $"/api/v1/admin/kyc-applications/{change}/start-review", new { });
        Assert.Equal(HttpStatusCode.OK, (await Post(reviewer, $"/api/v1/admin/kyc-applications/{change}/approve", new { }, await EtagAsync(reviewer, change))).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await Get(asWorker, "/api/v1/test-policy/provider")).StatusCode);
        await _factory.WithDbAsync(async db =>
        {
            Assert.Equal("Hari Prasad Thapa Magar", (await db.Set<WorkerProfile>().SingleAsync(w => w.UserId == user.UserId)).LegalFullName);
            Assert.Equal("Hari M.", (await db.Set<Provider>().SingleAsync(p => p.OwnerUserId == user.UserId)).DisplayName);
        });
    }

    // ---------- skill badges ----------

    [DatabaseFact]
    public async Task Skill_checks_and_label_revocation()
    {
        var (journey, _, reviewer) = await SetupAsync();
        var (user, id) = await journey.SubmittedIndividualAsync();
        var providerId = await _factory.WithDbValueAsync(db => db.Set<Provider>().Where(p => p.OwnerUserId == user.UserId).Select(p => p.PublicId).SingleAsync());
        var categoryId = await _factory.WithDbValueAsync(db => db.Set<Core.Catalog.ServiceCategory>().Where(c => c.SortOrder == 99).Select(c => c.PublicId).FirstAsync());
        var check = new { badge = "SkillChecked", categoryId, checkType = "TradeCheck", checkedOn = "2026-11-29", outcome = "Passed", evidenceNote = "Practical tap test." };

        Assert.Equal("PROVIDER_NOT_APPROVED", (await Json(await Post(reviewer, $"/api/v1/admin/providers/{providerId}/badges", check))).GetProperty("code").GetString());
        await Post(reviewer, $"/api/v1/admin/kyc-applications/{id}/start-review", new { });
        await Post(reviewer, $"/api/v1/admin/kyc-applications/{id}/approve", new { }, await EtagAsync(reviewer, id));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post(reviewer, $"/api/v1/admin/providers/{providerId}/badges", check with { badge = "IdVerified" })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Post(reviewer, $"/api/v1/admin/providers/{providerId}/badges", check with { outcome = "NotPassed" })).StatusCode);
        var granted = await Json(await Post(reviewer, $"/api/v1/admin/providers/{providerId}/badges", check));
        Assert.True(granted.GetProperty("badgeGranted").GetBoolean());
        Assert.Equal("ALREADY_IN_STATE", (await Json(await Post(reviewer, $"/api/v1/admin/providers/{providerId}/badges", check))).GetProperty("code").GetString());
        await _factory.WithDbAsync(async db =>
            Assert.Equal(2, await db.Set<ApplicationCheck>().CountAsync(c => c.CheckCode.StartsWith("skill-check:"))));

        var badgeId = granted.GetProperty("badgePublicId").GetGuid();
        var revokeUrl = $"/api/v1/admin/providers/{providerId}/badges/{badgeId}/revoke";
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post(reviewer, revokeUrl, new { reason = new { text = "no" } })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Post(reviewer, revokeUrl, new { reason = new { text = "Trade check certificate was withdrawn." } })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Post(reviewer, revokeUrl, new { reason = new { text = "Trade check certificate was withdrawn." } })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Post(reviewer, $"/api/v1/admin/providers/{Guid.NewGuid()}/badges/{badgeId}/revoke",
            new { reason = new { text = "Trade check certificate was withdrawn." } })).StatusCode);
    }

    // ---------- helpers ----------

    private Task<HttpResponseMessage> Get(TestAccount account, string url) => _client.SendAsync(account, HttpMethod.Get, url);

    private Task<HttpResponseMessage> Post(TestAccount account, string url, object body, string? ifMatch = null) =>
        _client.SendAsync(account, HttpMethod.Post, url, body, idempotencyKey: true, ifMatch: ifMatch);

    private async Task<string> EtagAsync(TestAccount reviewer, Guid id) =>
        (await Get(reviewer, $"/api/v1/admin/kyc-applications/{id}")).Headers.ETag!.Tag.Trim('"');

    private async Task<string?> CodeAsync(TestAccount account, string url)
    {
        var response = await Get(account, url);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        return (await Json(response)).GetProperty("code").GetString();
    }

    private static Task<JsonElement> Json(HttpResponseMessage response) => ProviderJourney.Json(response);
}
