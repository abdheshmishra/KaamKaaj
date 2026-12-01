using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;
using WorkerMarketplace.Tests.Providers;

namespace WorkerMarketplace.Tests.Companies;

/// <summary>
/// Company details, invitations, joining, removing members, and keeping each company's data to itself.
/// Runs on the real SQL Server; every test is rolled back.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class CompanyTests : IDisposable
{
    private const string CompanyProfile = "/api/v1/company/profile";
    private const string Members = "/api/v1/company/members";
    private const string Invitations = "/api/v1/company/invitations";

    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public CompanyTests()
    {
        _factory = new AuthApiFactory(DatabaseFactAttribute.ConnectionString ?? "Data Source=(none)");
        _client = _factory.CreateHttpsClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    // ---------- company details ----------

    [DatabaseFact]
    public async Task Admin_sees_company_details_and_can_change_contact_details()
    {
        var company = await ApprovedCompanyAsync();
        var current = await Send(company.Admin, HttpMethod.Get, CompanyProfile);
        var body = await Json(current);
        Assert.Equal("Valley Plumbers Pvt. Ltd.", body.GetProperty("legalName").GetString());
        Assert.Equal("Test Metro", body.GetProperty("officeWard").GetProperty("municipality").GetProperty("name")
            .GetString());

        var changes = ProfileInput(body, contactPhone: "9812300000", tradeName: "Valley Plumbing Co.");
        var updated = await Send(company.Admin, HttpMethod.Put, CompanyProfile, changes, Etag(current));

        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var updatedBody = await Json(updated);
        Assert.Equal("+9779812300000", updatedBody.GetProperty("contactPhone").GetString());
        Assert.NotEqual(Etag(current), Etag(updated));
        await _factory.WithDbAsync(async db =>
        {
            var provider = await db.Set<Provider>().SingleAsync(p => p.PublicId == company.CompanyId);
            Assert.Equal("Valley Plumbing Co.", provider.DisplayName);
            Assert.True(await db.Set<AuditLog>().AnyAsync(a =>
                a.Action == "company.profile-update" && a.EntityId == company.CompanyId.ToString()));
        });
    }

    [DatabaseFact]
    public async Task Changing_legal_details_needs_a_new_review_and_saves_nothing()
    {
        var company = await ApprovedCompanyAsync();
        var current = await Send(company.Admin, HttpMethod.Get, CompanyProfile);
        var body = await Json(current);

        var newPan = ProfileInput(body, panVatNo: "612345678", contactPhone: "9812300000");
        var refused = await Send(company.Admin, HttpMethod.Put, CompanyProfile, newPan, Etag(current));
        var stale = await Send(company.Admin, HttpMethod.Put, CompanyProfile, ProfileInput(body), "AAAAAAAAAAA=");

        Assert.Equal("REVIEW_REQUIRED", (await Json(refused)).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        var after = await Json(await Send(company.Admin, HttpMethod.Get, CompanyProfile));
        Assert.Equal(body.GetProperty("contactPhone").GetString(), after.GetProperty("contactPhone").GetString());
    }

    [DatabaseFact]
    public async Task Members_and_customers_cannot_use_company_admin_pages()
    {
        var company = await ApprovedCompanyAsync();
        var member = await JoinedMemberAsync(company);
        var customer = await TestAccounts.CreateAsync(_factory, [RoleId.Customer]);

        var asMember = await Send(member.Account, HttpMethod.Get, CompanyProfile);
        var asCustomer = await Send(customer, HttpMethod.Get, Members);

        Assert.Equal(HttpStatusCode.Forbidden, asMember.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, asCustomer.StatusCode);
    }

    // ---------- invitations ----------

    [DatabaseFact]
    public async Task Invite_sends_a_link_by_sms_and_shows_in_the_team_list()
    {
        var company = await ApprovedCompanyAsync();
        var invitee = await PersonAsync();

        var response = await Invite(company.Admin, invitee.Phone, "Ram (cleaner)");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await Json(response);
        Assert.Equal("Pending", body.GetProperty("status").GetString());
        Assert.StartsWith("+977 98XX-XXX-", body.GetProperty("maskedPhone").GetString());
        var expires = body.GetProperty("expiresAtUtc").GetDateTime();
        Assert.Equal(7, (int)Math.Round((expires - _factory.Clock.UtcNow.UtcDateTime).TotalDays));
        Assert.DoesNotContain("inv_", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.StartsWith("inv_", _factory.Sms.LastInvitationTokenFor(invitee.Phone), StringComparison.Ordinal);

        var team = await Json(await Send(company.Admin, HttpMethod.Get, Members));
        var listed = Assert.Single(team.GetProperty("invitations").EnumerateArray());
        Assert.Equal("Ram (cleaner)", listed.GetProperty("displayName").GetString());
    }

    [DatabaseFact]
    public async Task Inviting_the_same_number_again_needs_resend_which_cancels_the_old_link()
    {
        var company = await ApprovedCompanyAsync();
        var invitee = await PersonAsync();
        var first = await Json(await Invite(company.Admin, invitee.Phone));
        var firstToken = _factory.Sms.LastInvitationTokenFor(invitee.Phone);

        var again = await Invite(company.Admin, invitee.Phone);
        var resent = await Invite(company.Admin, invitee.Phone, resend: true);

        Assert.Equal("INVITATION_ALREADY_PENDING", (await Json(again)).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.Created, resent.StatusCode);
        var oldPreview = await Json(await _client.GetAsync($"{Invitations}/{firstToken}"));
        Assert.Equal("Revoked", oldPreview.GetProperty("status").GetString());
        Assert.NotEqual(first.GetProperty("invitationId").GetGuid(),
            (await Json(resent)).GetProperty("invitationId").GetGuid());
    }

    [DatabaseFact]
    public async Task Invite_refuses_own_number_and_people_who_are_already_providers()
    {
        var company = await ApprovedCompanyAsync();
        var (individual, _) = await company.Journey.SubmittedIndividualAsync();
        var individualPhone = await PhoneOfAsync(individual.UserId);

        var own = await Invite(company.Admin, await PhoneOfAsync(company.Admin.UserId));
        var worker = await Invite(company.Admin, individualPhone);

        Assert.Equal("OWN_PHONE", await FieldCode(own));
        var workerBody = await Json(worker);
        Assert.Equal("INVITEE_NOT_ELIGIBLE", workerBody.GetProperty("code").GetString());
        Assert.DoesNotContain("Valley", workerBody.ToString(), StringComparison.Ordinal);
    }

    [DatabaseFact]
    public async Task Invitation_link_shows_the_company_only_while_pending()
    {
        var company = await ApprovedCompanyAsync();
        var invitee = await PersonAsync();
        var invitation = await Json(await Invite(company.Admin, invitee.Phone));
        var token = _factory.Sms.LastInvitationTokenFor(invitee.Phone);
        var stranger = await PersonAsync();

        var anonymous = await Json(await _client.GetAsync($"{Invitations}/{token}"));
        var wrongNumber = await Send(stranger.Account, HttpMethod.Get, $"{Invitations}/{token}");
        var unknown = await _client.GetAsync($"{Invitations}/inv_unknown");
        var invitationId = invitation.GetProperty("invitationId").GetGuid();
        await Send(company.Admin, HttpMethod.Post, $"{Invitations}/{invitationId}/revoke", key: true);
        var afterRevoke = await Json(await _client.GetAsync($"{Invitations}/{token}"));

        Assert.Equal("Valley Plumbers", anonymous.GetProperty("companyTradeName").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, wrongNumber.StatusCode);
        Assert.DoesNotContain("Valley", await wrongNumber.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal("Revoked", afterRevoke.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, afterRevoke.GetProperty("companyTradeName").ValueKind);
        Assert.DoesNotContain(_factory.Logs.Lines, line => line.Contains(token, StringComparison.Ordinal));
    }

    [DatabaseFact]
    public async Task Cancelling_works_once_and_an_expired_invitation_is_shown_as_expired()
    {
        var company = await ApprovedCompanyAsync();
        var first = await PersonAsync();
        var second = await PersonAsync();
        var cancelled = await Json(await Invite(company.Admin, first.Phone));
        var cancelledId = cancelled.GetProperty("invitationId").GetGuid();
        await Invite(company.Admin, second.Phone);

        var revoke = await Send(company.Admin, HttpMethod.Post, $"{Invitations}/{cancelledId}/revoke", key: true);
        var revokeAgain = await Send(company.Admin, HttpMethod.Post, $"{Invitations}/{cancelledId}/revoke", key: true);
        _factory.Clock.Advance(TimeSpan.FromDays(8));
        var team = await Json(await Send(company.Admin, HttpMethod.Get, $"{Members}?status=Invited"));

        Assert.Equal(HttpStatusCode.NoContent, revoke.StatusCode);
        Assert.Equal("INVITATION_NOT_PENDING", (await Json(revokeAgain)).GetProperty("code").GetString());
        var listed = Assert.Single(team.GetProperty("invitations").EnumerateArray());
        Assert.Equal("Expired", listed.GetProperty("status").GetString());
    }

    // ---------- joining ----------

    [DatabaseFact]
    public async Task Accepting_creates_the_membership_role_and_an_id_check_to_fill_in()
    {
        var company = await ApprovedCompanyAsync();
        var invitee = await PersonAsync();
        await Invite(company.Admin, invitee.Phone);
        var token = _factory.Sms.LastInvitationTokenFor(invitee.Phone);

        var accepted = await Send(invitee.Account, HttpMethod.Post, $"{Invitations}/{token}/accept", key: true);
        var acceptedAgain = await Send(invitee.Account, HttpMethod.Post, $"{Invitations}/{token}/accept", key: true);

        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        var body = await Json(accepted);
        var membership = body.GetProperty("membership");
        Assert.Equal("Valley Plumbers", membership.GetProperty("companyTradeName").GetString());
        Assert.False(membership.GetProperty("canBeAssigned").GetBoolean());
        Assert.Equal("CompanyMember", body.GetProperty("roleGranted").GetString());
        Assert.Equal("INVITATION_NOT_PENDING", (await Json(acceptedAgain)).GetProperty("code").GetString());

        var applicationId = body.GetProperty("applicationId").GetGuid();
        var mine = await Json(await Send(invitee.Account, HttpMethod.Get, "/api/v1/provider-applications/me"));
        Assert.Contains(mine.GetProperty("items").EnumerateArray(), item =>
            item.GetProperty("applicationId").GetGuid() == applicationId
            && item.GetProperty("type").GetString() == "Member"
            && item.GetProperty("status").GetString() == "Draft");

        // The owner's own ID isn't checked yet either, so both are listed as waiting for the ID check.
        var pendingKyc = await Json(await Send(company.Admin, HttpMethod.Get, $"{Members}?status=PendingKyc"));
        var listed = pendingKyc.GetProperty("members").EnumerateArray()
            .Single(m => !m.GetProperty("isOwner").GetBoolean());
        Assert.Equal("Draft", listed.GetProperty("kycStatus").GetString());
        Assert.False(listed.TryGetProperty("documents", out _));
    }

    [DatabaseFact]
    public async Task Accept_is_refused_for_another_number_an_expired_link_and_an_individual_worker()
    {
        var company = await ApprovedCompanyAsync();
        var invitee = await PersonAsync();
        var stranger = await PersonAsync();
        await Invite(company.Admin, invitee.Phone);
        var token = _factory.Sms.LastInvitationTokenFor(invitee.Phone);
        var lateInvitee = await PersonAsync();
        await Invite(company.Admin, lateInvitee.Phone);
        var lateToken = _factory.Sms.LastInvitationTokenFor(lateInvitee.Phone);

        // The invitee starts signing up as an individual worker after being invited.
        await company.Journey.StartAsync(invitee.Account, "Individual");
        var otherNumber = await Send(stranger.Account, HttpMethod.Post, $"{Invitations}/{token}/accept", key: true);
        var individual = await Send(invitee.Account, HttpMethod.Post, $"{Invitations}/{token}/accept", key: true);
        _factory.Clock.Advance(TimeSpan.FromDays(8));
        var expired = await Send(lateInvitee.Account, HttpMethod.Post, $"{Invitations}/{lateToken}/accept",
            key: true);

        Assert.Equal("INVITATION_PHONE_MISMATCH", (await Json(otherNumber)).GetProperty("code").GetString());
        Assert.Equal("PROVIDER_IDENTITY_CONFLICT", (await Json(individual)).GetProperty("code").GetString());
        Assert.Equal("INVITATION_NOT_PENDING", (await Json(expired)).GetProperty("code").GetString());
    }

    [DatabaseFact]
    public async Task Invitation_can_be_accepted_from_the_banner_in_the_app()
    {
        var company = await ApprovedCompanyAsync();
        var invitee = await PersonAsync();
        var stranger = await PersonAsync();
        await Invite(company.Admin, invitee.Phone);

        var mine = await Json(await Send(invitee.Account, HttpMethod.Get, "/api/v1/provider-applications/me"));
        var banner = mine.GetProperty("pendingInvitation");
        var invitationId = banner.GetProperty("invitationId").GetGuid();
        var acceptUrl = $"/api/v1/me/company-invitations/{invitationId}/accept";
        var byStranger = await Send(stranger.Account, HttpMethod.Post, acceptUrl, key: true);
        var accepted = await Send(invitee.Account, HttpMethod.Post, acceptUrl, key: true);

        Assert.Equal("Valley Plumbers", banner.GetProperty("companyTradeName").GetString());
        Assert.Equal(HttpStatusCode.NotFound, byStranger.StatusCode);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        var token = _factory.Sms.LastInvitationTokenFor(invitee.Phone);
        var preview = await Json(await _client.GetAsync($"{Invitations}/{token}"));
        Assert.Equal("Accepted", preview.GetProperty("status").GetString());
    }

    // ---------- removing members ----------

    [DatabaseFact]
    public async Task Removing_a_member_ends_their_access_at_once()
    {
        var company = await ApprovedCompanyAsync();
        var member = await JoinedMemberAsync(company);

        var removed = await Deactivate(company.Admin, member.MemberId, "Left the company");
        var removedAgain = await Deactivate(company.Admin, member.MemberId, "Left the company");

        Assert.Equal(HttpStatusCode.OK, removed.StatusCode);
        Assert.Equal("Deactivated", (await Json(removed)).GetProperty("status").GetString());
        Assert.Equal("INVALID_STATE_TRANSITION", (await Json(removedAgain)).GetProperty("code").GetString());
        var refresh = await _client.PostAsJsonAsync("/api/v1/auth/refresh",
            new { refreshToken = member.Account.RefreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
        var daysOff = await Send(member.Account, HttpMethod.Get, "/api/v1/provider/days-off");
        Assert.Contains(daysOff.StatusCode, new[] { HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden });
        await _factory.WithDbAsync(async db => Assert.True(await db.Set<AuditLog>().AnyAsync(a =>
            a.Action == "company.member-deactivate" && a.Note == "Left the company")));
    }

    [DatabaseFact]
    public async Task Admins_cannot_remove_themselves_or_the_company_owner()
    {
        var company = await ApprovedCompanyAsync();
        var secondAdmin = await SecondAdminAsync(company);
        var team = await Json(await Send(company.Admin, HttpMethod.Get, Members));
        var ownerMemberId = team.GetProperty("members").EnumerateArray()
            .Single(m => m.GetProperty("isOwner").GetBoolean())
            .GetProperty("memberId").GetGuid();

        var self = await Deactivate(company.Admin, ownerMemberId, "Testing");
        var owner = await Deactivate(secondAdmin, ownerMemberId, "Testing");
        var noReason = await Deactivate(secondAdmin, ownerMemberId, "");

        Assert.Equal("CANNOT_DEACTIVATE_SELF", await FieldCode(self));
        Assert.Equal("CANNOT_DEACTIVATE_OWNER", await FieldCode(owner));
        Assert.Equal("REQUIRED", await FieldCode(noReason));
    }

    // ---------- keeping companies apart ----------

    [DatabaseFact]
    public async Task One_company_cannot_see_or_change_another_companys_team()
    {
        var companyA = await ApprovedCompanyAsync();
        var companyB = await ApprovedCompanyAsync(companyA.Data);
        var memberOfA = await JoinedMemberAsync(companyA);
        var inviteeOfA = await PersonAsync();
        var invitationOfA = await Json(await Invite(companyA.Admin, inviteeOfA.Phone));
        var invitationId = invitationOfA.GetProperty("invitationId").GetGuid();

        var teamOfB = await Json(await Send(companyB.Admin, HttpMethod.Get, Members));
        var revoke = await Send(companyB.Admin, HttpMethod.Post, $"{Invitations}/{invitationId}/revoke", key: true);
        var deactivate = await Deactivate(companyB.Admin, memberOfA.MemberId, "Not ours");

        Assert.DoesNotContain(teamOfB.GetProperty("members").EnumerateArray(), m =>
            m.GetProperty("memberId").GetGuid() == memberOfA.MemberId);
        Assert.Empty(teamOfB.GetProperty("invitations").EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, revoke.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deactivate.StatusCode);
        await _factory.WithDbAsync(async db => Assert.Equal(2, await db.Set<AuditLog>().CountAsync(a =>
            a.Action == "company.cross-company-denied" && a.ActorUserId == companyB.Admin.UserId)));
    }

    // ---------- setup ----------

    private sealed record ApprovedCompany(TestAccount Admin, Guid CompanyId, ProviderJourney Journey,
        ProviderTestData Data);

    private sealed record Person(TestAccount Account, string Phone);

    private sealed record JoinedMember(TestAccount Account, Guid MemberId);

    /// <summary>An approved company signed in as its admin. A second company in the same test reuses the data.</summary>
    private async Task<ApprovedCompany> ApprovedCompanyAsync(ProviderTestData? existingData = null)
    {
        var data = existingData ?? await ProviderTestData.CreateAsync(_factory);
        var journey = new ProviderJourney(_factory, _client, data);
        var reviewer = await TestAccounts.StaffAsync(_factory, "kyc.review");
        var (owner, applicationId) = await journey.SubmittedCompanyAsync();
        await ApproveAsync(reviewer, applicationId);
        var admin = await TestAccounts.AddSessionAsync(_factory, owner, ClientApp.ProviderWeb, RoleId.CompanyAdmin);
        var companyId = await _factory.WithDbValueAsync(db => db.Set<Provider>()
            .Where(p => p.OwnerUserId == owner.UserId && p.Type == ProviderType.Company)
            .Select(p => p.PublicId)
            .SingleAsync());
        return new ApprovedCompany(admin, companyId, journey, data);
    }

    /// <summary>A signed-in customer who could be invited.</summary>
    private async Task<Person> PersonAsync()
    {
        var account = await TestAccounts.CreateAsync(_factory, [RoleId.Customer]);
        return new Person(account, await PhoneOfAsync(account.UserId));
    }

    /// <summary>A person invited by SMS who accepted, signed in as company member.</summary>
    private async Task<JoinedMember> JoinedMemberAsync(ApprovedCompany company)
    {
        var invitee = await PersonAsync();
        await Invite(company.Admin, invitee.Phone);
        var token = _factory.Sms.LastInvitationTokenFor(invitee.Phone);
        var accepted = await Send(invitee.Account, HttpMethod.Post, $"{Invitations}/{token}/accept", key: true);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);

        var account = await TestAccounts.AddSessionAsync(_factory, invitee.Account, ClientApp.ProviderApp,
            RoleId.CompanyMember);
        var memberId = await _factory.WithDbValueAsync(db => db.Set<CompanyMember>()
            .Where(m => m.UserId == invitee.Account.UserId && m.Status == MemberStatus.Active)
            .Select(m => m.PublicId)
            .SingleAsync());
        return new JoinedMember(account, memberId);
    }

    /// <summary>
    /// Another company admin besides the owner. Admins can only be added by support for now, so the membership is
    /// created directly in the database.
    /// </summary>
    private async Task<TestAccount> SecondAdminAsync(ApprovedCompany company)
    {
        var user = await TestAccounts.CreateAsync(_factory, [RoleId.Customer, RoleId.CompanyAdmin]);
        await _factory.WithDbAsync(async db =>
        {
            var companyRow = await db.Set<Provider>().SingleAsync(p => p.PublicId == company.CompanyId);
            db.Add(new CompanyMember
            {
                CompanyProviderId = companyRow.Id, UserId = user.UserId, MemberRole = MemberRole.CompanyAdmin,
                JoinedAt = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
        });
        return await TestAccounts.AddSessionAsync(_factory, user, ClientApp.ProviderWeb, RoleId.CompanyAdmin);
    }

    private async Task ApproveAsync(TestAccount reviewer, Guid applicationId)
    {
        var applicationUrl = $"/api/v1/admin/kyc-applications/{applicationId}";
        await Send(reviewer, HttpMethod.Post, $"{applicationUrl}/start-review", new { }, key: true);
        var etag = Etag(await Send(reviewer, HttpMethod.Get, applicationUrl));

        var approved = await Send(reviewer, HttpMethod.Post, $"{applicationUrl}/approve", new { }, etag, key: true);

        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
    }

    // ---------- requests ----------

    private Task<HttpResponseMessage> Invite(TestAccount admin, string phone, string? displayName = null,
        bool resend = false) =>
        Send(admin, HttpMethod.Post, Invitations,
            new { phoneNumber = phone[4..], displayName, resend }, key: true);

    private Task<HttpResponseMessage> Deactivate(TestAccount admin, Guid memberId, string reason) =>
        Send(admin, HttpMethod.Post, $"{Members}/{memberId}/deactivate", new { reason }, key: true);

    /// <summary>The editable company details as currently shown, with the given fields changed.</summary>
    private static object ProfileInput(JsonElement current, string? contactPhone = null, string? tradeName = null,
        string? panVatNo = null) => new
    {
        legalName = current.GetProperty("legalName").GetString(),
        tradeName = tradeName ?? current.GetProperty("tradeName").GetString(),
        registrationNo = current.GetProperty("registrationNo").GetString(),
        panVatNo = panVatNo ?? current.GetProperty("panVatNo").GetString(),
        officeAddressText = current.GetProperty("officeAddressText").GetString(),
        officeWardId = current.GetProperty("officeWard").GetProperty("wardId").GetInt32(),
        contactPhone = contactPhone ?? current.GetProperty("contactPhone").GetString(),
        email = "office@valleyplumbers.example",
        representativeTitle = "Director",
    };

    private Task<string> PhoneOfAsync(long userId) =>
        _factory.WithDbValueAsync(db => db.Set<User>().Where(u => u.Id == userId).Select(u => u.PhoneNumber!)
            .SingleAsync());

    private Task<HttpResponseMessage> Send(TestAccount account, HttpMethod method, string url, object? body = null,
        string? ifMatch = null, bool key = false) =>
        _client.SendAsync(account, method, url, body, idempotencyKey: key, ifMatch: ifMatch);

    private static string Etag(HttpResponseMessage response) => response.Headers.ETag!.Tag.Trim('"');

    private static async Task<string?> FieldCode(HttpResponseMessage response)
    {
        var body = await Json(response);
        if (!body.TryGetProperty("errors", out var errors))
        {
            return body.GetProperty("code").GetString();
        }

        return errors.EnumerateObject().First().Value[0].GetString();
    }

    private static Task<JsonElement> Json(HttpResponseMessage response) => ProviderJourney.Json(response);
}
