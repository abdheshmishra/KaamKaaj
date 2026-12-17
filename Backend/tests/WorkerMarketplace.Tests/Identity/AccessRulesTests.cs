using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using WorkerMarketplace.API.Identity;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Tests.Database;

namespace WorkerMarketplace.Tests.Identity;

/// <summary>
/// Access rules, role switching and sessions on the real SQL Server.
/// Each test runs in its own rolled-back transaction.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class AccessRulesTests : IDisposable
{
    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public AccessRulesTests()
    {
        _factory = new AuthApiFactory(DatabaseFactAttribute.ConnectionString ?? "Data Source=(none)");
        _client = _factory.CreateHttpsClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    // ---------- policies ----------

    [DatabaseFact]
    public async Task Endpoints_without_a_policy_still_need_sign_in()
    {
        var withoutAttribute = await _client.GetAsync("/api/v1/test-policy/no-attribute");
        var customerOnly = await _client.GetAsync("/api/v1/test-policy/customer");

        Assert.Equal(HttpStatusCode.Unauthorized, withoutAttribute.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, customerOnly.StatusCode);
    }

    [DatabaseFact]
    public async Task Customer_reaches_customer_actions_only()
    {
        var user = await TestAccounts.CreateAsync(_factory, [RoleId.Customer]);

        Assert.Equal(HttpStatusCode.OK, await StatusAsync(user, "customer"));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(user, "applicant"));
        Assert.Equal("FORBIDDEN", await CodeAsync(user, "provider"));
        Assert.Equal("FORBIDDEN", await CodeAsync(user, "staff-kyc"));
        Assert.Equal("FORBIDDEN", await CodeAsync(user, "support"));
    }

    [DatabaseFact]
    public async Task Worker_who_is_not_approved_gets_provider_not_approved()
    {
        var user = await TestAccounts.CreateAsync(_factory, [RoleId.Customer, RoleId.IndividualWorker],
            app: ClientApp.ProviderApp, activeRole: RoleId.IndividualWorker);

        var providerCode = await CodeAsync(user, "provider");
        var customerCode = await CodeAsync(user, "customer");

        Assert.Equal("PROVIDER_NOT_APPROVED", providerCode);
        // The active role is the worker role, so customer actions are closed.
        Assert.Equal("FORBIDDEN", customerCode);
    }

    [DatabaseFact]
    public async Task Company_member_without_active_membership_is_refused()
    {
        var user = await TestAccounts.CreateAsync(_factory, [RoleId.Customer, RoleId.CompanyMember],
            app: ClientApp.ProviderApp, activeRole: RoleId.CompanyMember);

        var code = await CodeAsync(user, "company-member");

        Assert.Equal("FORBIDDEN", code);
    }

    [DatabaseFact]
    public async Task Revoked_role_stops_working_immediately()
    {
        var user = await TestAccounts.CreateAsync(_factory, [RoleId.Customer]);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(user, "customer"));

        await _factory.WithDbAsync(db => db.Set<UserRole>()
            .Where(r => r.UserId == user.UserId)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.RevokedAt, DateTime.UtcNow)));
        Forget(user);

        Assert.Equal("FORBIDDEN", await CodeAsync(user, "customer"));
    }

    [DatabaseFact]
    public async Task Suspended_account_can_only_see_its_notice_and_sign_out()
    {
        var user = await TestAccounts.CreateAsync(_factory, [RoleId.Customer], status: UserStatus.Suspended);

        var signedInCode = await CodeAsync(user, "signed-in");
        var customerCode = await CodeAsync(user, "customer");
        var suspendedAllowed = await StatusAsync(user, "suspended-ok");
        var me = await _client.SendAsync(user, HttpMethod.Get, "/api/v1/auth/me");
        var logout = await _client.SendAsync(user, HttpMethod.Post, "/api/v1/auth/logout");

        Assert.Equal("ACCOUNT_SUSPENDED", signedInCode);
        Assert.Equal("ACCOUNT_SUSPENDED", customerCode);
        Assert.Equal(HttpStatusCode.OK, suspendedAllowed);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
    }

    [DatabaseFact]
    public async Task Restricted_account_cannot_create_bookings_but_can_use_the_rest()
    {
        var user = await TestAccounts.CreateAsync(_factory, [RoleId.Customer], status: UserStatus.Restricted);

        var customerStatus = await StatusAsync(user, "customer");
        var blocked = await _client.SendAsync(user, HttpMethod.Post, "/api/v1/test-policy/create-booking");

        Assert.Equal(HttpStatusCode.OK, customerStatus);
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        Assert.Equal("ACCOUNT_RESTRICTED", (await Json(blocked)).GetProperty("code").GetString());
    }

    [DatabaseFact]
    public async Task Status_change_applies_on_the_next_request()
    {
        var user = await TestAccounts.CreateAsync(_factory, [RoleId.Customer]);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(user, "customer"));

        await _factory.WithDbAsync(db => db.Set<User>()
            .Where(u => u.Id == user.UserId)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.Status, UserStatus.Suspended)));
        Forget(user);

        Assert.Equal("ACCOUNT_SUSPENDED", await CodeAsync(user, "customer"));
    }

    [DatabaseFact]
    public async Task Staff_reach_only_the_actions_their_permissions_allow()
    {
        var kycReviewer = await StaffAsync(RoleId.Admin, "kyc.review");
        var supportAgent = await StaffAsync(RoleId.SupportAgent, "cases.assigned");

        Assert.Equal(HttpStatusCode.OK, await StatusAsync(kycReviewer, "staff-kyc"));
        Assert.Equal("FORBIDDEN", await CodeAsync(kycReviewer, "support"));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(supportAgent, "support"));
        Assert.Equal("FORBIDDEN", await CodeAsync(supportAgent, "staff-kyc"));
        // Staff are not provider applicants.
        Assert.Equal("FORBIDDEN", await CodeAsync(kycReviewer, "applicant"));
    }

    [DatabaseFact]
    public async Task Removed_staff_permission_stops_working_on_the_next_request()
    {
        var kycReviewer = await StaffAsync(RoleId.Admin, "kyc.review");
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(kycReviewer, "staff-kyc"));

        // The old token still lists the permission; the current grants decide.
        await _factory.WithDbAsync(db => db.Set<StaffPermission>()
            .Where(p => p.UserId == kycReviewer.UserId)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.RevokedAt, DateTime.UtcNow)));
        Forget(kycReviewer);

        Assert.Equal("FORBIDDEN", await CodeAsync(kycReviewer, "staff-kyc"));
    }

    // ---------- active role ----------

    [DatabaseFact]
    public async Task Customer_and_worker_can_switch_on_the_website()
    {
        var user = await TestAccounts.CreateAsync(_factory, [RoleId.Customer, RoleId.IndividualWorker],
            app: ClientApp.CustomerWeb);

        var response = await SwitchAsync(user, "IndividualWorker");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await Json(response);
        var accessToken = new JsonWebToken(body.GetProperty("accessToken").GetString());
        Assert.Equal("IndividualWorker", body.GetProperty("activeRole").GetString());
        Assert.Equal("IndividualWorker", accessToken.GetClaim("role").Value);
        // On the website the refresh token goes in a cookie, not the body.
        Assert.False(body.TryGetProperty("refreshToken", out _));
    }

    [DatabaseFact]
    public async Task Switching_role_rotates_the_refresh_token_and_remembers_the_new_role()
    {
        var user = await TestAccounts.CreateAsync(_factory, [RoleId.Customer, RoleId.IndividualWorker],
            app: ClientApp.CustomerWeb);
        var switched = await SwitchAsync(user, "IndividualWorker");
        Assert.Equal(HttpStatusCode.OK, switched.StatusCode);
        _factory.Clock.Advance(TimeSpan.FromSeconds(31)); // past the grace period for lost replies (D-074)

        var oldRefresh = await RefreshAsync(user.RefreshToken);

        Assert.Equal(HttpStatusCode.Unauthorized, oldRefresh.StatusCode);
        await _factory.WithDbAsync(async db =>
        {
            var session = await db.Set<UserSession>().SingleAsync(s => s.PublicId == user.SessionId);
            Assert.Equal(RoleId.IndividualWorker, session.ActiveRoleId);
        });
    }

    [DatabaseFact]
    public async Task Customer_app_hands_off_to_the_provider_app_instead_of_switching()
    {
        var user = await TestAccounts.CreateAsync(_factory, [RoleId.Customer, RoleId.IndividualWorker],
            app: ClientApp.CustomerApp);

        var response = await SwitchAsync(user, "IndividualWorker");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [DatabaseFact]
    public async Task Role_switch_is_refused_for_roles_not_held_not_active_or_for_staff()
    {
        var user = await TestAccounts.CreateAsync(_factory, [RoleId.Customer, RoleId.CompanyMember],
            app: ClientApp.CustomerWeb);

        var neverHeld = await SwitchAsync(user, "CompanyAdmin");
        var noActiveMembership = await SwitchAsync(user, "CompanyMember");
        var staffRole = await SwitchAsync(user, "Admin");

        Assert.Equal(HttpStatusCode.Forbidden, neverHeld.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, noActiveMembership.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, staffRole.StatusCode);
    }

    [DatabaseFact]
    public async Task Role_switch_without_a_role_is_rejected()
    {
        var user = await TestAccounts.CreateAsync(_factory, [RoleId.Customer, RoleId.CompanyMember],
            app: ClientApp.CustomerWeb);

        var response = await _client.SendAsync(user, HttpMethod.Put, "/api/v1/auth/me/active-role", new { });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    // ---------- sessions ----------

    [DatabaseFact]
    public async Task Sessions_list_shows_my_devices_only_and_marks_the_current_one()
    {
        var phone = await TestAccounts.CreateAsync(_factory, [RoleId.Customer]);
        await TestAccounts.AddSessionAsync(_factory, phone, ClientApp.CustomerWeb);
        var stranger = await TestAccounts.CreateAsync(_factory, [RoleId.Customer]);

        var response = await _client.SendAsync(phone, HttpMethod.Get, "/api/v1/auth/sessions");

        var body = await Json(response);
        var items = body.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(2, items.Count);
        Assert.Single(items, item =>
            item.GetProperty("isCurrent").GetBoolean() && item.GetProperty("sessionId").GetGuid() == phone.SessionId);
        Assert.DoesNotContain(items, item => item.GetProperty("sessionId").GetGuid() == stranger.SessionId);
    }

    [DatabaseFact]
    public async Task Revoking_a_session_needs_an_idempotency_key()
    {
        var phone = await TestAccounts.CreateAsync(_factory, [RoleId.Customer]);
        var laptop = await TestAccounts.AddSessionAsync(_factory, phone, ClientApp.CustomerWeb);

        var revokeUrl = $"/api/v1/auth/sessions/{laptop.SessionId}/revoke";

        var response = await _client.SendAsync(phone, HttpMethod.Post, revokeUrl);

        Assert.Equal((HttpStatusCode)428, response.StatusCode);
        Assert.Equal("IDEMPOTENCY_KEY_REQUIRED", (await Json(response)).GetProperty("code").GetString());
    }

    [DatabaseFact]
    public async Task Revoking_another_device_signs_it_out_and_keeps_this_one()
    {
        var phone = await TestAccounts.CreateAsync(_factory, [RoleId.Customer]);
        var laptop = await TestAccounts.AddSessionAsync(_factory, phone, ClientApp.CustomerWeb);

        var revoke = await RevokeAsync(phone, laptop.SessionId);
        var laptopRefresh = await RefreshAsync(laptop.RefreshToken);
        var phoneRefresh = await RefreshAsync(phone.RefreshToken);
        var revokeAgain = await RevokeAsync(phone, laptop.SessionId);

        Assert.Equal(HttpStatusCode.NoContent, revoke.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, laptopRefresh.StatusCode);
        Assert.Equal(HttpStatusCode.OK, phoneRefresh.StatusCode);
        // Revoking the same session again is harmless.
        Assert.Equal(HttpStatusCode.NoContent, revokeAgain.StatusCode);
    }

    [DatabaseFact]
    public async Task Someone_elses_session_cannot_be_revoked()
    {
        var phone = await TestAccounts.CreateAsync(_factory, [RoleId.Customer]);
        var stranger = await TestAccounts.CreateAsync(_factory, [RoleId.Customer]);

        var revoke = await RevokeAsync(phone, stranger.SessionId);
        var strangerRefresh = await RefreshAsync(stranger.RefreshToken);

        Assert.Equal(HttpStatusCode.NotFound, revoke.StatusCode);
        Assert.Equal(HttpStatusCode.OK, strangerRefresh.StatusCode);
    }

    // ---------- helpers ----------

    private Task<TestAccount> StaffAsync(RoleId role, string permission) =>
        TestAccounts.CreateAsync(_factory, [role], staffPermissions: [permission], app: ClientApp.AdminWeb,
            activeRole: role);

    private void Forget(TestAccount user) =>
        _factory.Services.GetRequiredService<IUserAccessCache>().Forget(user.PublicId);

    private async Task<HttpStatusCode> StatusAsync(TestAccount user, string probe)
    {
        var response = await _client.SendAsync(user, HttpMethod.Get, "/api/v1/test-policy/" + probe);
        return response.StatusCode;
    }

    private async Task<string?> CodeAsync(TestAccount user, string probe)
    {
        var response = await _client.SendAsync(user, HttpMethod.Get, "/api/v1/test-policy/" + probe);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        return (await Json(response)).GetProperty("code").GetString();
    }

    private Task<HttpResponseMessage> SwitchAsync(TestAccount user, string role) =>
        _client.SendAsync(user, HttpMethod.Put, "/api/v1/auth/me/active-role", new { role });

    private Task<HttpResponseMessage> RevokeAsync(TestAccount user, Guid sessionId) =>
        _client.SendAsync(user, HttpMethod.Post, $"/api/v1/auth/sessions/{sessionId}/revoke", idempotencyKey: true);

    private Task<HttpResponseMessage> RefreshAsync(string token) =>
        _client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = token });

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
}
