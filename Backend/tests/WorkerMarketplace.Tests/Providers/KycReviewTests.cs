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
/// Verification queue, decisions, approval effects, badges and the provider access rules on the real SQL Server.
/// Each test is one rolled-back transaction.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class KycReviewTests : IDisposable
{
    private const string Applications = "/api/v1/admin/kyc-applications";
    private const string ProviderOnlyProbe = "/api/v1/test-policy/provider";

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

    // ---------- queue, search, detail ----------

    [DatabaseFact]
    public async Task Queue_lists_submitted_application_with_masked_phone_and_no_birth_date()
    {
        var (journey, _, reviewer) = await SetupAsync();
        var (_, id) = await journey.SubmittedIndividualAsync("Sabin Shrestha Queue");

        var response = await Get(reviewer, $"{Applications}?type=Individual&status=Submitted");
        var queue = await Json(response);

        var item = FindApplication(queue, id);
        Assert.Equal("Sabin Shrestha Queue", item.GetProperty("applicantName").GetString());
        Assert.Matches("^9[78]XX-XXX-[0-9]{3}$", item.GetProperty("phoneMasked").GetString());
        Assert.Equal(3, item.GetProperty("documentCount").GetInt32());
        Assert.False(item.TryGetProperty("dateOfBirth", out _));
    }

    [DatabaseFact]
    public async Task Search_finds_application_by_phone_ending_or_name_and_does_not_log_the_phone()
    {
        var (journey, _, reviewer) = await SetupAsync();
        var (user, id) = await journey.SubmittedIndividualAsync("Sabin Shrestha Queue");
        var phone = await _factory.WithDbValueAsync(db =>
            db.Set<User>().Where(u => u.Id == user.UserId).Select(u => u.PhoneNumber!).SingleAsync());
        var phoneEnding = phone[^4..];

        foreach (var searchText in new[] { phoneEnding, "Queue" })
        {
            var response = await _client.SendAsync(reviewer, HttpMethod.Post, $"{Applications}/search",
                new { q = searchText });
            var found = await Json(response);

            Assert.Contains(found.GetProperty("items").EnumerateArray(),
                item => item.GetProperty("applicationPublicId").GetGuid() == id);
        }

        Assert.DoesNotContain(_factory.Logs.Lines, line =>
            line.Contains(phoneEnding + "\"", StringComparison.Ordinal)
            && line.Contains("search", StringComparison.Ordinal));
    }

    [DatabaseFact]
    public async Task Queue_and_search_refuse_bad_filters_and_staff_without_verification_permission()
    {
        var (_, _, reviewer) = await SetupAsync();
        var catalogStaff = await TestAccounts.StaffAsync(_factory, "catalog.manage");

        var tooShortSearch = await _client.SendAsync(reviewer, HttpMethod.Post, $"{Applications}/search",
            new { q = "x" });
        var unknownStatus = await Get(reviewer, $"{Applications}?status=Lost");
        var backwardsDates = await Json(await Get(reviewer, $"{Applications}?from=2026-12-10&to=2026-12-01"));
        var wrongStaff = await Get(catalogStaff, Applications);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, tooShortSearch.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, unknownStatus.StatusCode);
        Assert.Equal("DATE_RANGE_INVALID", backwardsDates.GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, wrongStaff.StatusCode);
    }

    [DatabaseFact]
    public async Task Detail_shows_what_to_check_and_is_audited()
    {
        var (journey, _, reviewer) = await SetupAsync();
        var (_, id) = await journey.SubmittedIndividualAsync();

        var detail = await Json(await Get(reviewer, $"{Applications}/{id}"));
        var unknown = await Get(reviewer, $"{Applications}/{Guid.NewGuid()}");

        var applicant = detail.GetProperty("applicant");
        Assert.Equal("Ram Bahadur Karki", applicant.GetProperty("legalFullName").GetString());
        Assert.False(applicant.GetProperty("under18").GetBoolean());
        Assert.Empty(detail.GetProperty("missingSlots").EnumerateArray());
        Assert.Equal(3, detail.GetProperty("documents").GetArrayLength());
        Assert.Equal("Tap repair (test)", detail.GetProperty("services")[0].GetProperty("service").GetString());
        Assert.Equal("Test Metro, Ward 1", detail.GetProperty("serviceAreas")[0].GetString());
        Assert.Equal(["startReview"], detail.GetProperty("allowedActions").EnumerateArray().Select(a => a.GetString()));
        await _factory.WithDbAsync(async db =>
            Assert.True(await db.Set<AuditLog>().AnyAsync(a =>
                a.Action == "kyc.view" && a.EntityId == id.ToString() && a.ActorUserId == reviewer.UserId)));
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    // ---------- start review and checks ----------

    [DatabaseFact]
    public async Task Only_one_reviewer_can_take_an_application()
    {
        var (journey, _, reviewer) = await SetupAsync();
        var otherReviewer = await TestAccounts.StaffAsync(_factory, "kyc.review");
        var (_, id) = await journey.SubmittedIndividualAsync();

        var checkBeforeStart = await Post(reviewer, $"{Applications}/{id}/checks",
            new { checkCode = "age-18", passed = true });
        var firstStart = await StartReviewAsync(reviewer, id);
        var secondStart = await Json(await StartReviewAsync(otherReviewer, id));

        Assert.Equal(HttpStatusCode.Conflict, checkBeforeStart.StatusCode);
        Assert.Equal(HttpStatusCode.OK, firstStart.StatusCode);
        Assert.Equal("INVALID_STATE_TRANSITION", secondStart.GetProperty("code").GetString());
        Assert.Equal("UnderReview", secondStart.GetProperty("currentStatus").GetString());
    }

    [DatabaseFact]
    public async Task Reviewer_records_known_checks_and_application_stays_under_review()
    {
        var (journey, _, reviewer) = await SetupAsync();
        var (user, id) = await journey.SubmittedIndividualAsync();
        await StartReviewAsync(reviewer, id);

        var unknownCheck = await Post(reviewer, $"{Applications}/{id}/checks",
            new { checkCode = "made-up", passed = true });
        var selfieCheck = await Post(reviewer, $"{Applications}/{id}/checks",
            new { checkCode = "selfie-match", passed = true, note = "Face matches." });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, unknownCheck.StatusCode);
        Assert.Equal(HttpStatusCode.Created, selfieCheck.StatusCode);
        await _factory.WithDbAsync(async db =>
        {
            var provider = await db.Set<Provider>().SingleAsync(p => p.OwnerUserId == user.UserId);
            Assert.Equal(ProviderStatus.UnderReview, provider.Status);
        });
    }

    // ---------- approve ----------

    [DatabaseFact]
    public async Task Approval_makes_the_worker_a_bookable_provider_with_labels()
    {
        var (journey, _, reviewer) = await SetupAsync();
        var (user, id) = await journey.SubmittedIndividualAsync();
        var asWorker = await WorkerSessionAsync(user);
        Assert.Equal("PROVIDER_NOT_APPROVED", await ForbiddenCodeAsync(asWorker, ProviderOnlyProbe));
        await StartReviewAsync(reviewer, id);

        var staleApproval = await Post(reviewer, $"{Applications}/{id}/approve", new { }, "AAAAAAAAAAA=");
        var approvalResponse = await Post(reviewer, $"{Applications}/{id}/approve", new { note = "All clear." },
            await EtagAsync(reviewer, id));
        var approved = await Json(approvalResponse);

        Assert.Equal(HttpStatusCode.PreconditionFailed, staleApproval.StatusCode);
        Assert.Equal("Approved", approved.GetProperty("status").GetString());
        Assert.Contains("IdVerified", Badges(approved));
        await _factory.WithDbAsync(async db =>
        {
            var provider = await db.Set<Provider>().SingleAsync(p => p.OwnerUserId == user.UserId);
            var profile = await db.Set<WorkerProfile>().SingleAsync(w => w.UserId == user.UserId);
            Assert.Equal(ProviderStatus.Approved, provider.Status);
            Assert.NotNull(provider.ApprovedAt);
            Assert.NotNull(profile.IdVerifiedAt);
            Assert.True(await db.Set<KycDocument>().AllAsync(d =>
                d.OwnerUserId != user.UserId || d.ReviewStatus == KycReviewStatus.Accepted));
        });
    }

    [DatabaseFact]
    public async Task Approved_worker_passes_the_provider_access_rule_and_cannot_be_approved_twice()
    {
        var (journey, _, reviewer) = await SetupAsync();
        var (user, id) = await journey.SubmittedIndividualAsync();
        var asWorker = await WorkerSessionAsync(user);
        await StartReviewAsync(reviewer, id);
        await ApproveAsync(reviewer, id);

        var providerOnly = await Get(asWorker, ProviderOnlyProbe);
        var secondApproval = await Json(await ApproveAsync(reviewer, id));

        Assert.Equal(HttpStatusCode.OK, providerOnly.StatusCode);
        Assert.Equal("INVALID_STATE_TRANSITION", secondApproval.GetProperty("code").GetString());
    }

    [DatabaseFact]
    public async Task Approval_is_refused_when_a_document_is_missing()
    {
        var (journey, _, reviewer) = await SetupAsync();
        var (user, id) = await journey.SubmittedIndividualAsync();
        await StartReviewAsync(reviewer, id);
        await _factory.WithDbAsync(async db =>
        {
            var selfie = await db.Set<KycDocument>().SingleAsync(d =>
                d.OwnerUserId == user.UserId && d.DocumentType == KycDocumentType.Selfie);
            selfie.IsActive = false;
            await db.SaveChangesAsync();
        });

        var missing = await Json(await ApproveAsync(reviewer, id));

        Assert.Equal("KYC_DOCUMENTS_MISSING", missing.GetProperty("code").GetString());
        Assert.Equal("Selfie", missing.GetProperty("errors").GetProperty("documents")[0].GetString());
    }

    [DatabaseFact]
    public async Task Approval_is_refused_when_the_applicant_is_under_18()
    {
        var (journey, _, reviewer) = await SetupAsync();
        var (user, id) = await journey.SubmittedIndividualAsync();
        await StartReviewAsync(reviewer, id);
        await _factory.WithDbAsync(async db =>
        {
            var profile = await db.Set<WorkerProfile>().SingleAsync(w => w.UserId == user.UserId);
            profile.DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-17);
            await db.SaveChangesAsync();
        });

        var young = await Json(await ApproveAsync(reviewer, id));

        Assert.Equal("APPLICANT_UNDER_18", young.GetProperty("code").GetString());
    }

    // ---------- reject and request changes ----------

    [DatabaseFact]
    public async Task Rejection_sets_the_30_day_wait_and_tells_the_applicant_why()
    {
        var (journey, _, reviewer) = await SetupAsync();
        var (user, id) = await journey.SubmittedIndividualAsync();
        await StartReviewAsync(reviewer, id);
        var etag = await EtagAsync(reviewer, id);
        const string reason = "The selfie does not match the citizenship photo.";

        var tooShortReason = await Post(reviewer, $"{Applications}/{id}/reject",
            new { reason = new { text = "short" } }, etag);
        var rejected = await Json(await Post(reviewer, $"{Applications}/{id}/reject",
            new { reason = new { code = "selfie-mismatch", text = reason } }, etag));
        var view = await Json(await _client.SendAsync(user, HttpMethod.Get, $"/api/v1/provider-applications/{id}"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, tooShortReason.StatusCode);
        Assert.Equal("Rejected", rejected.GetProperty("status").GetString());
        var wait = rejected.GetProperty("reapplyAllowedAfterUtc").GetDateTime() - _factory.Clock.UtcNow.UtcDateTime;
        Assert.InRange(wait.TotalDays, 29.99, 30.01);
        var decision = view.GetProperty("decision");
        Assert.Equal(reason, decision.GetProperty("note").GetString());
        Assert.False(decision.TryGetProperty("reviewer", out _));
        await _factory.WithDbAsync(async db =>
        {
            var provider = await db.Set<Provider>().SingleAsync(p => p.OwnerUserId == user.UserId);
            Assert.Equal(ProviderStatus.Rejected, provider.Status);
        });
    }

    [DatabaseFact]
    public async Task Request_changes_returns_it_to_the_applicant()
    {
        var (journey, _, reviewer) = await SetupAsync();
        var (user, id) = await journey.SubmittedIndividualAsync();
        await StartReviewAsync(reviewer, id);
        var reason = new
        {
            code = "document-unreadable",
            text = "The back of your citizenship is blurred. Please upload a clearer photo.",
        };

        var response = await Post(reviewer, $"{Applications}/{id}/request-changes", new { reason },
            await EtagAsync(reviewer, id));
        var result = await Json(response);
        var view = await Json(await _client.SendAsync(user, HttpMethod.Get, $"/api/v1/provider-applications/{id}"));

        Assert.Equal("ChangesRequested", result.GetProperty("status").GetString());
        Assert.Equal("ChangesRequested", view.GetProperty("status").GetString());
        Assert.StartsWith("The back of your citizenship",
            view.GetProperty("decision").GetProperty("note").GetString(), StringComparison.Ordinal);
    }

    // ---------- companies and members ----------

    [DatabaseFact]
    public async Task Company_approval_gives_business_label_but_admin_is_not_assignable_yet()
    {
        var (journey, _, reviewer) = await SetupAsync();
        var (owner, companyApplication) = await journey.SubmittedCompanyAsync();
        await StartReviewAsync(reviewer, companyApplication);

        var approved = await Json(await ApproveAsync(reviewer, companyApplication));
        var asAdmin = await TestAccounts.AddSessionAsync(_factory, owner, ClientApp.ProviderWeb, RoleId.CompanyAdmin);
        var providerOnly = await Get(asAdmin, ProviderOnlyProbe);

        Assert.Equal(["BusinessVerified"], Badges(approved));
        Assert.Equal(HttpStatusCode.OK, providerOnly.StatusCode);
        await _factory.WithDbAsync(async db =>
        {
            var member = await db.Set<CompanyMember>().SingleAsync(m => m.UserId == owner.UserId);
            Assert.False(member.CanBeAssigned);
        });
    }

    [DatabaseFact]
    public async Task Company_admin_becomes_assignable_after_their_own_id_check_is_approved()
    {
        var (journey, _, reviewer) = await SetupAsync();
        var (owner, companyApplication) = await journey.SubmittedCompanyAsync();
        await StartReviewAsync(reviewer, companyApplication);
        await ApproveAsync(reviewer, companyApplication);

        // The admin asks to verify their own ID so they can take jobs themselves.
        var memberApplication = await journey.SubmittedPersonAsync(owner, "Member", "Bikash Adhikari");
        var queue = await Json(await Get(reviewer, $"{Applications}?type=Member"));
        await StartReviewAsync(reviewer, memberApplication);
        var approval = await ApproveAsync(reviewer, memberApplication);

        var queueItem = FindApplication(queue, memberApplication);
        Assert.True(queueItem.GetProperty("isCompanyAdminIdCheck").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, approval.StatusCode);
        await _factory.WithDbAsync(async db =>
        {
            var member = await db.Set<CompanyMember>().SingleAsync(m => m.UserId == owner.UserId);
            var profile = await db.Set<WorkerProfile>().SingleAsync(w => w.UserId == owner.UserId);
            Assert.True(member.CanBeAssigned);
            Assert.NotNull(profile.IdVerifiedAt);
        });
    }

    [DatabaseFact]
    public async Task Id_change_pauses_bookability_until_approved_then_applies_the_new_name()
    {
        var (journey, _, reviewer) = await SetupAsync();
        var (user, firstApplication) = await journey.SubmittedIndividualAsync("Hari Prasad Thapa");
        await StartReviewAsync(reviewer, firstApplication);
        await ApproveAsync(reviewer, firstApplication);
        var asWorker = await WorkerSessionAsync(user);
        Assert.Equal(HttpStatusCode.OK, (await Get(asWorker, ProviderOnlyProbe)).StatusCode);

        var idChange = await journey.SubmittedPersonAsync(user, "IdChange", "Hari Prasad Thapa Magar");
        _factory.Services.GetRequiredService<API.Identity.IUserAccessCache>().Forget(user.PublicId);

        // The new ID is waiting for review, so the provider is paused.
        Assert.Equal("PROVIDER_NOT_APPROVED", await ForbiddenCodeAsync(asWorker, ProviderOnlyProbe));

        var detail = await Json(await Get(reviewer, $"{Applications}/{idChange}"));
        await StartReviewAsync(reviewer, idChange);
        var approval = await ApproveAsync(reviewer, idChange);
        var providerOnly = await Get(asWorker, ProviderOnlyProbe);

        Assert.Contains(detail.GetProperty("rereviewDiff").EnumerateArray(),
            change => change.GetProperty("field").GetString() == "legalFullName");
        Assert.Equal(HttpStatusCode.OK, approval.StatusCode);
        Assert.Equal(HttpStatusCode.OK, providerOnly.StatusCode);
        await _factory.WithDbAsync(async db =>
        {
            var profile = await db.Set<WorkerProfile>().SingleAsync(w => w.UserId == user.UserId);
            var provider = await db.Set<Provider>().SingleAsync(p => p.OwnerUserId == user.UserId);
            Assert.Equal("Hari Prasad Thapa Magar", profile.LegalFullName);
            Assert.Equal("Hari M.", provider.DisplayName);
        });
    }

    // ---------- skill badges ----------

    [DatabaseFact]
    public async Task Skill_badge_needs_an_approved_provider_and_a_passed_check()
    {
        var (journey, _, reviewer) = await SetupAsync();
        var (user, id) = await journey.SubmittedIndividualAsync();
        var badgesUrl = $"/api/v1/admin/providers/{await ProviderIdAsync(user)}/badges";
        var categoryId = await TestCategoryIdAsync();
        var check = new
        {
            badge = "SkillChecked", categoryId, checkType = "TradeCheck", checkedOn = "2026-11-29",
            outcome = "Passed", evidenceNote = "Practical tap test.",
        };

        var beforeApproval = await Json(await Post(reviewer, badgesUrl, check));
        await StartReviewAsync(reviewer, id);
        await ApproveAsync(reviewer, id);
        var wrongBadge = await Post(reviewer, badgesUrl, check with { badge = "IdVerified" });
        var failedCheck = await Post(reviewer, badgesUrl, check with { outcome = "NotPassed" });
        var granted = await Json(await Post(reviewer, badgesUrl, check));
        var grantedAgain = await Json(await Post(reviewer, badgesUrl, check));

        Assert.Equal("PROVIDER_NOT_APPROVED", beforeApproval.GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, wrongBadge.StatusCode);
        Assert.Equal(HttpStatusCode.Created, failedCheck.StatusCode);
        Assert.True(granted.GetProperty("badgeGranted").GetBoolean());
        Assert.Equal("ALREADY_IN_STATE", grantedAgain.GetProperty("code").GetString());
        await _factory.WithDbAsync(async db =>
            Assert.Equal(2, await db.Set<ApplicationCheck>().CountAsync(c => c.CheckCode.StartsWith("skill-check:"))));
    }

    [DatabaseFact]
    public async Task Skill_badge_can_be_revoked_once_with_a_proper_reason()
    {
        var (journey, _, reviewer) = await SetupAsync();
        var (user, id) = await journey.SubmittedIndividualAsync();
        var providerId = await ProviderIdAsync(user);
        await StartReviewAsync(reviewer, id);
        await ApproveAsync(reviewer, id);
        var categoryId = await TestCategoryIdAsync();
        var check = new
        {
            badge = "SkillChecked", categoryId, checkType = "TradeCheck", checkedOn = "2026-11-29",
            outcome = "Passed", evidenceNote = "Practical tap test.",
        };
        var granted = await Json(await Post(reviewer, $"/api/v1/admin/providers/{providerId}/badges", check));
        var badgeId = granted.GetProperty("badgePublicId").GetGuid();
        var revokeUrl = $"/api/v1/admin/providers/{providerId}/badges/{badgeId}/revoke";
        var goodReason = new { reason = new { text = "Trade check certificate was withdrawn." } };

        var tooShortReason = await Post(reviewer, revokeUrl, new { reason = new { text = "no" } });
        var revoked = await Post(reviewer, revokeUrl, goodReason);
        var revokedAgain = await Post(reviewer, revokeUrl, goodReason);
        var unknownProvider = await Post(reviewer,
            $"/api/v1/admin/providers/{Guid.NewGuid()}/badges/{badgeId}/revoke", goodReason);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, tooShortReason.StatusCode);
        Assert.Equal(HttpStatusCode.OK, revoked.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, revokedAgain.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknownProvider.StatusCode);
    }

    // ---------- helpers ----------

    private async Task<(ProviderJourney Journey, ProviderTestData Data, TestAccount Reviewer)> SetupAsync()
    {
        var data = await ProviderTestData.CreateAsync(_factory);
        var reviewer = await TestAccounts.StaffAsync(_factory, "kyc.review");
        return (new ProviderJourney(_factory, _client, data), data, reviewer);
    }

    private Task<TestAccount> WorkerSessionAsync(TestAccount user) =>
        TestAccounts.AddSessionAsync(_factory, user, ClientApp.ProviderApp, RoleId.IndividualWorker);

    private static IEnumerable<string?> Badges(JsonElement approval) =>
        approval.GetProperty("badgesGranted").EnumerateArray().Select(badge => badge.GetString());

    private static JsonElement FindApplication(JsonElement queue, Guid applicationId) =>
        queue.GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("applicationPublicId").GetGuid() == applicationId);

    private Task<Guid> ProviderIdAsync(TestAccount user) =>
        _factory.WithDbValueAsync(db =>
            db.Set<Provider>().Where(p => p.OwnerUserId == user.UserId).Select(p => p.PublicId).SingleAsync());

    /// <summary>The test category from <see cref="ProviderTestData"/> (the only one with sort order 99).</summary>
    private Task<Guid> TestCategoryIdAsync() =>
        _factory.WithDbValueAsync(db =>
            db.Set<Core.Catalog.ServiceCategory>().Where(c => c.SortOrder == 99).Select(c => c.PublicId).FirstAsync());

    private Task<HttpResponseMessage> StartReviewAsync(TestAccount reviewer, Guid id) =>
        Post(reviewer, $"{Applications}/{id}/start-review", new { });

    private async Task<HttpResponseMessage> ApproveAsync(TestAccount reviewer, Guid id) =>
        await Post(reviewer, $"{Applications}/{id}/approve", new { }, await EtagAsync(reviewer, id));

    private Task<HttpResponseMessage> Get(TestAccount account, string url) =>
        _client.SendAsync(account, HttpMethod.Get, url);

    private Task<HttpResponseMessage> Post(TestAccount account, string url, object body, string? ifMatch = null) =>
        _client.SendAsync(account, HttpMethod.Post, url, body, idempotencyKey: true, ifMatch: ifMatch);

    private async Task<string> EtagAsync(TestAccount reviewer, Guid id) =>
        (await Get(reviewer, $"{Applications}/{id}")).Headers.ETag!.Tag.Trim('"');

    private async Task<string?> ForbiddenCodeAsync(TestAccount account, string url)
    {
        var response = await Get(account, url);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        return (await Json(response)).GetProperty("code").GetString();
    }

    private static Task<JsonElement> Json(HttpResponseMessage response) => ProviderJourney.Json(response);
}
