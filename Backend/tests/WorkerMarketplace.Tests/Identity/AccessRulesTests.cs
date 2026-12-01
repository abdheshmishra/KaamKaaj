using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Tests.Database;

namespace WorkerMarketplace.Tests.Identity;

/// <summary>
/// Access rules, role switching and sessions on the real SQL Server (API_CONTRACT §2–§3, API_AUTH §1).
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
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/v1/test-policy/no-attribute")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/v1/test-policy/customer")).StatusCode);
    }

    [DatabaseFact]
    public async Task Customer_reaches_customer_actions_only()
    {
        var user = await CreateUserAsync([RoleId.Customer]);

        Assert.Equal(HttpStatusCode.OK, await StatusAsync(user, "customer"));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(user, "applicant"));
        Assert.Equal("FORBIDDEN", await CodeAsync(user, "provider"));
        Assert.Equal("FORBIDDEN", await CodeAsync(user, "staff-kyc"));
        Assert.Equal("FORBIDDEN", await CodeAsync(user, "support"));
    }

    [DatabaseFact]
    public async Task Worker_who_is_not_approved_gets_provider_not_approved()
    {
        var user = await CreateUserAsync([RoleId.Customer, RoleId.IndividualWorker], activeRole: RoleId.IndividualWorker,
            app: ClientApp.ProviderApp);

        Assert.Equal("PROVIDER_NOT_APPROVED", await CodeAsync(user, "provider"));
        Assert.Equal("FORBIDDEN", await CodeAsync(user, "customer")); // active role is the worker role
    }

    [DatabaseFact]
    public async Task Company_member_without_active_membership_is_refused()
    {
        var user = await CreateUserAsync([RoleId.Customer, RoleId.CompanyMember], activeRole: RoleId.CompanyMember,
            app: ClientApp.ProviderApp);

        Assert.Equal("FORBIDDEN", await CodeAsync(user, "company-member"));
    }

    [DatabaseFact]
    public async Task Revoked_role_stops_working_immediately()
    {
        var user = await CreateUserAsync([RoleId.Customer]);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(user, "customer"));

        await _factory.WithDbAsync(db => db.Set<UserRole>().Where(r => r.UserId == user.UserId)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.RevokedAtUtc, DateTime.UtcNow)));
        Forget(user);

        Assert.Equal("FORBIDDEN", await CodeAsync(user, "customer"));
    }

    [DatabaseFact]
    public async Task Suspended_account_can_only_see_its_notice_and_sign_out()
    {
        var user = await CreateUserAsync([RoleId.Customer], status: UserStatus.Suspended);

        Assert.Equal("ACCOUNT_SUSPENDED", await CodeAsync(user, "signed-in"));
        Assert.Equal("ACCOUNT_SUSPENDED", await CodeAsync(user, "customer"));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(user, "suspended-ok"));
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(user, HttpMethod.Get, "/api/v1/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(user, HttpMethod.Post, "/api/v1/auth/logout")).StatusCode);
    }

    [DatabaseFact]
    public async Task Restricted_account_cannot_create_bookings_but_can_use_the_rest()
    {
        var user = await CreateUserAsync([RoleId.Customer], status: UserStatus.Restricted);

        Assert.Equal(HttpStatusCode.OK, await StatusAsync(user, "customer"));
        var blocked = await SendAsync(user, HttpMethod.Post, "/api/v1/test-policy/create-booking");
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        Assert.Equal("ACCOUNT_RESTRICTED", (await Json(blocked)).GetProperty("code").GetString());
    }

    [DatabaseFact]
    public async Task Status_change_applies_on_the_next_request()
    {
        var user = await CreateUserAsync([RoleId.Customer]);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(user, "customer"));

        await _factory.WithDbAsync(db => db.Set<User>().Where(u => u.Id == user.UserId)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.Status, UserStatus.Suspended)));
        Forget(user);

        Assert.Equal("ACCOUNT_SUSPENDED", await CodeAsync(user, "customer"));
    }

    [DatabaseFact]
    public async Task Staff_permissions_are_checked_against_current_grants()
    {
        var kyc = await CreateUserAsync([RoleId.Admin], staffPermissions: ["kyc.review"], app: ClientApp.AdminWeb, activeRole: RoleId.Admin);
        var agent = await CreateUserAsync([RoleId.SupportAgent], staffPermissions: ["cases.assigned"], app: ClientApp.AdminWeb, activeRole: RoleId.SupportAgent);

        Assert.Equal(HttpStatusCode.OK, await StatusAsync(kyc, "staff-kyc"));
        Assert.Equal("FORBIDDEN", await CodeAsync(kyc, "support"));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(agent, "support"));
        Assert.Equal("FORBIDDEN", await CodeAsync(agent, "staff-kyc"));
        Assert.Equal("FORBIDDEN", await CodeAsync(kyc, "applicant")); // staff are not provider applicants

        // Removing the permission works on the next request, even though the old token still lists it.
        await _factory.WithDbAsync(db => db.Set<StaffPermission>().Where(p => p.UserId == kyc.UserId)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.RevokedAtUtc, DateTime.UtcNow)));
        Forget(kyc);
        Assert.Equal("FORBIDDEN", await CodeAsync(kyc, "staff-kyc"));
    }

    // ---------- active role ----------

    [DatabaseFact]
    public async Task Customer_and_worker_can_switch_on_the_website()
    {
        var user = await CreateUserAsync([RoleId.Customer, RoleId.IndividualWorker], app: ClientApp.CustomerWeb);

        var response = await SwitchAsync(user, "IndividualWorker");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await Json(response);
        Assert.Equal("IndividualWorker", body.GetProperty("activeRole").GetString());
        Assert.Equal("IndividualWorker", new JsonWebToken(body.GetProperty("accessToken").GetString()).GetClaim("role").Value);
        Assert.False(body.TryGetProperty("refreshToken", out _)); // web: cookie

        // The old refresh token was rotated; the session now remembers the new role.
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(user.RefreshToken)).StatusCode);
        await _factory.WithDbAsync(async db =>
            Assert.Equal(RoleId.IndividualWorker, (await db.Set<UserSession>().SingleAsync(s => s.PublicId == user.SessionId)).ActiveRoleId));
    }

    [DatabaseFact]
    public async Task Role_switch_refusals()
    {
        var customerApp = await CreateUserAsync([RoleId.Customer, RoleId.IndividualWorker], app: ClientApp.CustomerApp);
        Assert.Equal(HttpStatusCode.Forbidden, (await SwitchAsync(customerApp, "IndividualWorker")).StatusCode); // hand-off to provider app

        var web = await CreateUserAsync([RoleId.Customer, RoleId.CompanyMember], app: ClientApp.CustomerWeb);
        Assert.Equal(HttpStatusCode.Forbidden, (await SwitchAsync(web, "CompanyAdmin")).StatusCode);   // never held
        Assert.Equal(HttpStatusCode.Forbidden, (await SwitchAsync(web, "CompanyMember")).StatusCode);  // no active membership
        Assert.Equal(HttpStatusCode.Forbidden, (await SwitchAsync(web, "Admin")).StatusCode);          // staff role
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await SendAsync(web, HttpMethod.Put, "/api/v1/auth/me/active-role", new { })).StatusCode);
    }

    // ---------- sessions ----------

    [DatabaseFact]
    public async Task Sessions_list_and_revoke_another_device()
    {
        var phone = await CreateUserAsync([RoleId.Customer]);
        var laptop = await AddSessionAsync(phone, ClientApp.CustomerWeb);
        var stranger = await CreateUserAsync([RoleId.Customer]);

        var list = await Json(await SendAsync(phone, HttpMethod.Get, "/api/v1/auth/sessions"));
        var items = list.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(2, items.Count);
        Assert.Single(items, i => i.GetProperty("isCurrent").GetBoolean() && i.GetProperty("sessionId").GetGuid() == phone.SessionId);
        Assert.DoesNotContain(items, i => i.GetProperty("sessionId").GetGuid() == stranger.SessionId);

        var missingKey = await SendAsync(phone, HttpMethod.Post, $"/api/v1/auth/sessions/{laptop.SessionId}/revoke");
        Assert.Equal((HttpStatusCode)428, missingKey.StatusCode);
        Assert.Equal("IDEMPOTENCY_KEY_REQUIRED", (await Json(missingKey)).GetProperty("code").GetString());

        Assert.Equal(HttpStatusCode.NoContent, (await RevokeAsync(phone, laptop.SessionId)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(laptop.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(phone.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await RevokeAsync(phone, laptop.SessionId)).StatusCode); // again: harmless

        Assert.Equal(HttpStatusCode.NotFound, (await RevokeAsync(phone, stranger.SessionId)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(stranger.RefreshToken)).StatusCode);
    }

    // ---------- helpers ----------

    private sealed record TestUser(long UserId, Guid PublicId, Guid SessionId, string AccessToken, string RefreshToken);

    private async Task<TestUser> CreateUserAsync(RoleId[] roles, UserStatus status = UserStatus.Active,
        string[]? staffPermissions = null, ClientApp app = ClientApp.CustomerApp, RoleId activeRole = RoleId.Customer)
    {
        var isStaff = staffPermissions is not null;
        User? user = null;
        await _factory.WithDbAsync(async db =>
        {
            user = new User
            {
                PhoneNumber = "+977" + AuthApiFactory.RandomPhone(), Status = status, IsStaff = isStaff,
                Email = isStaff ? $"staff-{Guid.NewGuid():N}@example.com" : null,
            };
            var granter = new User { Email = $"granter-{Guid.NewGuid():N}@example.com", IsStaff = true, Status = UserStatus.Active };
            db.AddRange(user, granter);
            await db.SaveChangesAsync();
            foreach (var role in roles)
            {
                db.Add(new UserRole { UserId = user.Id, RoleId = role, GrantedAtUtc = DateTime.UtcNow });
            }

            foreach (var code in staffPermissions ?? [])
            {
                var permissionId = await db.Set<Permission>().Where(p => p.Code == code).Select(p => p.Id).SingleAsync();
                db.Add(new StaffPermission { UserId = user.Id, PermissionId = permissionId, GrantedByUserId = granter.Id, GrantedAtUtc = DateTime.UtcNow });
            }

            await db.SaveChangesAsync();
        });
        var session = await AddSessionAsync(new TestUser(user!.Id, user.PublicId, Guid.Empty, "", ""), app, activeRole, staffPermissions ?? []);
        return session;
    }

    private async Task<TestUser> AddSessionAsync(TestUser user, ClientApp app, RoleId activeRole = RoleId.Customer,
        string[]? permissions = null)
    {
        var refresh = Secrets.NewRefreshToken();
        UserSession? session = null;
        await _factory.WithDbAsync(async db =>
        {
            session = new UserSession { UserId = user.UserId, ActiveRoleId = activeRole, App = app, LastSeenAtUtc = DateTime.UtcNow };
            db.Add(session);
            await db.SaveChangesAsync();
            db.Add(new RefreshToken
            {
                SessionId = session.Id, UserId = user.UserId, TokenHash = Secrets.HashToken(refresh),
                FamilyId = Guid.CreateVersion7(), ExpiresAtUtc = _factory.Clock.UtcNow.UtcDateTime.AddDays(30),
            });
            await db.SaveChangesAsync();
        });
        var issuer = _factory.Services.GetRequiredService<IAccessTokenIssuer>();
        var access = issuer.Issue(new AccessTokenRequest(user.PublicId, session!.PublicId, activeRole, "en", permissions ?? []));
        return user with { SessionId = session.PublicId, AccessToken = access.Token, RefreshToken = refresh };
    }

    private void Forget(TestUser user) => _factory.Services.GetRequiredService<IUserAccessCache>().Forget(user.PublicId);

    private async Task<HttpResponseMessage> SendAsync(TestUser user, HttpMethod method, string url, object? body = null,
        bool idempotencyKey = false)
    {
        using var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", user.AccessToken);
        if (idempotencyKey)
        {
            request.Headers.Add(RequireIdempotencyKeyAttribute.HeaderName, Guid.NewGuid().ToString());
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await _client.SendAsync(request);
    }

    private async Task<HttpStatusCode> StatusAsync(TestUser user, string probe) =>
        (await SendAsync(user, HttpMethod.Get, "/api/v1/test-policy/" + probe)).StatusCode;

    private async Task<string?> CodeAsync(TestUser user, string probe)
    {
        var response = await SendAsync(user, HttpMethod.Get, "/api/v1/test-policy/" + probe);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        return (await Json(response)).GetProperty("code").GetString();
    }

    private Task<HttpResponseMessage> SwitchAsync(TestUser user, string role) =>
        SendAsync(user, HttpMethod.Put, "/api/v1/auth/me/active-role", new { role });

    private Task<HttpResponseMessage> RevokeAsync(TestUser user, Guid sessionId) =>
        SendAsync(user, HttpMethod.Post, $"/api/v1/auth/sessions/{sessionId}/revoke", idempotencyKey: true);

    private Task<HttpResponseMessage> RefreshAsync(string token) =>
        _client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = token });

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
}
