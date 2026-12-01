using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Infrastructure.Persistence;
using WorkerMarketplace.Tests.Database;

namespace WorkerMarketplace.Tests.Identity;

/// <summary>
/// Staff sign-in end to end on the real SQL Server (API_AUTH_CATALOG_PROVIDERS §1, FR-AUTH-014).
/// Each test runs in its own rolled-back transaction.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class StaffFlowTests : IDisposable
{
    private const string Password = "correct horse battery";
    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public StaffFlowTests()
    {
        _factory = new AuthApiFactory(DatabaseFactAttribute.ConnectionString ?? "Data Source=(none)");
        _client = _factory.CreateHttpsClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    // ---------- step 1: email + password ----------

    [DatabaseFact]
    public async Task Staff_signs_in_with_password_then_phone_code()
    {
        var staff = await CreateStaffAsync(permissions: ["dashboard.view", "kyc.review"]);

        var step1 = await StaffLoginAsync(staff.Email, Password);
        Assert.Equal(HttpStatusCode.OK, step1.StatusCode);
        var challenge = await Json(step1);
        Assert.StartsWith("ch_", challenge.GetProperty("challengeId").GetString(), StringComparison.Ordinal);
        Assert.Equal($"+977 98XX-XXX-X{staff.Phone[^2..]}", challenge.GetProperty("maskedPhone").GetString());
        Assert.DoesNotContain(staff.Phone, await step1.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        var step2 = await VerifyStaffAsync(challenge, _factory.Sms.LastCodeFor(staff.Phone));
        Assert.Equal(HttpStatusCode.OK, step2.StatusCode);
        var tokens = await Json(step2);
        Assert.Equal("Admin", tokens.GetProperty("user").GetProperty("activeRole").GetString());
        Assert.False(tokens.TryGetProperty("refreshToken", out _)); // admin website: cookie only

        var jwt = new JsonWebToken(tokens.GetProperty("accessToken").GetString());
        Assert.Equal(["dashboard.view", "kyc.review"], jwt.Claims.Where(c => c.Type == "perm").Select(c => c.Value).Order());

        using var me = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/me");
        me.Headers.Authorization = new("Bearer", tokens.GetProperty("accessToken").GetString());
        var meBody = await Json(await _client.SendAsync(me));
        Assert.True(meBody.GetProperty("isStaff").GetBoolean());
        Assert.Equal(2, meBody.GetProperty("permissions").GetArrayLength());

        await AssertAuditAsync(staff.UserId, "auth.staff-password-check", "Success");
        await AssertAuditAsync(staff.UserId, "auth.staff-login", "Success");
    }

    [DatabaseFact]
    public async Task Every_step1_failure_gives_the_same_answer()
    {
        var staff = await CreateStaffAsync();
        var closed = await CreateStaffAsync(status: UserStatus.Deactivated);
        var notSetUp = await CreateStaffAsync(password: null, mustChangePassword: true);
        var customerEmail = $"cust-{Guid.NewGuid():N}@example.com";
        await _factory.WithDbAsync(async db =>
        {
            db.Add(new User { Email = customerEmail, PhoneNumber = "+977" + AuthApiFactory.RandomPhone(), Status = UserStatus.Active });
            await db.SaveChangesAsync();
        });

        var bodies = new List<string>();
        foreach (var (email, password) in new[]
                 {
                     (staff.Email, "wrong password!!"), ($"nobody-{Guid.NewGuid():N}@example.com", Password),
                     (customerEmail, Password), (closed.Email, Password), (notSetUp.Email, Password),
                 })
        {
            var response = await StaffLoginAsync(email, password);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            var body = await Json(response);
            Assert.Equal("INVALID_CREDENTIALS", body.GetProperty("code").GetString());
            bodies.Add(body.GetProperty("title").GetString() + "|" + body.GetProperty("type").GetString());
        }

        Assert.Single(bodies.Distinct());
        Assert.Empty(_factory.Sms.AllText);
    }

    [DatabaseFact]
    public async Task Five_wrong_passwords_lock_the_account_for_15_minutes()
    {
        var staff = await CreateStaffAsync();
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, (await StaffLoginAsync(staff.Email, "wrong password!!")).StatusCode);
        }

        var locked = await StaffLoginAsync(staff.Email, Password); // even the right password
        Assert.Equal(HttpStatusCode.TooManyRequests, locked.StatusCode);
        Assert.True(locked.Headers.RetryAfter?.Delta > TimeSpan.FromMinutes(14));
        await AssertAuditAsync(staff.UserId, "auth.staff-password-check", "Lockout");

        _factory.Clock.Advance(TimeSpan.FromMinutes(16));
        Assert.Equal(HttpStatusCode.OK, (await StaffLoginAsync(staff.Email, Password)).StatusCode);
    }

    [DatabaseFact]
    public async Task Staff_purpose_only_on_the_admin_website()
    {
        var staff = await CreateStaffAsync();
        var challenge = await Json(await StaffLoginAsync(staff.Email, Password));

        var wrongApp = await _client.PostAsJsonAsync("/api/v1/auth/verify-otp", new
        {
            purpose = "StaffLogin", challengeId = challenge.GetProperty("challengeId").GetString(),
            code = _factory.Sms.LastCodeFor(staff.Phone), app = "CustomerWeb",
        });

        Assert.Equal(HttpStatusCode.Forbidden, wrongApp.StatusCode);
    }

    [DatabaseFact]
    public async Task Wrong_staff_code_is_counted_and_audited()
    {
        var staff = await CreateStaffAsync();
        var challenge = await Json(await StaffLoginAsync(staff.Email, Password));
        var code = _factory.Sms.LastCodeFor(staff.Phone);

        var wrong = await VerifyStaffAsync(challenge, code == "000000" ? "111111" : "000000");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, wrong.StatusCode);
        Assert.Equal(4, (await Json(wrong)).GetProperty("attemptsRemaining").GetInt32());
        await AssertAuditAsync(staff.UserId, "auth.staff-login", "Failure");
    }

    [DatabaseFact]
    public async Task Resend_uses_the_challenge_and_forged_challenges_fail()
    {
        var staff = await CreateStaffAsync();
        var challenge = await Json(await StaffLoginAsync(staff.Email, Password));
        _factory.Clock.Advance(TimeSpan.FromSeconds(61));

        var resend = await _client.PostAsJsonAsync("/api/v1/auth/send-otp",
            new { purpose = "StaffLogin", challengeId = challenge.GetProperty("challengeId").GetString() });
        Assert.Equal(HttpStatusCode.Accepted, resend.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await VerifyStaffAsync(challenge, _factory.Sms.LastCodeFor(staff.Phone))).StatusCode);

        var forged = await _client.PostAsJsonAsync("/api/v1/auth/send-otp", new { purpose = "StaffLogin", challengeId = "ch_AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" });
        Assert.Equal(HttpStatusCode.NotFound, forged.StatusCode);
    }

    [DatabaseFact]
    public async Task Staff_session_ends_12_hours_after_sign_in_even_with_refreshes()
    {
        var staff = await CreateStaffAsync();
        var challenge = await Json(await StaffLoginAsync(staff.Email, Password));
        var signedIn = await Json(await VerifyStaffAsync(challenge, _factory.Sms.LastCodeFor(staff.Phone)));
        var sessionEnd = signedIn.GetProperty("refreshTokenExpiresAtUtc").GetDateTime();

        _factory.Clock.Advance(TimeSpan.FromHours(11));
        var refreshed = await _client.PostAsync("/api/v1/auth/refresh", null); // cookie
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        Assert.Equal(sessionEnd, (await Json(refreshed)).GetProperty("refreshTokenExpiresAtUtc").GetDateTime());

        _factory.Clock.Advance(TimeSpan.FromHours(1.1));
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.PostAsync("/api/v1/auth/refresh", null)).StatusCode);
    }

    // ---------- password links ----------

    [DatabaseFact]
    public async Task Set_up_link_sets_the_password_once_and_unlocks_and_signs_out()
    {
        var staff = await CreateStaffAsync();
        var challenge = await Json(await StaffLoginAsync(staff.Email, Password));
        Assert.Equal(HttpStatusCode.OK, (await VerifyStaffAsync(challenge, _factory.Sms.LastCodeFor(staff.Phone))).StatusCode);
        await _factory.WithDbAsync(async db =>
        {
            var user = await db.Set<User>().SingleAsync(u => u.Id == staff.UserId);
            user.LockedUntilUtc = _factory.Clock.UtcNow.UtcDateTime.AddMinutes(10);
            await db.SaveChangesAsync();
        });
        var token = await IssueLinkAsync(staff.UserId, StaffPasswordLinkPurpose.Reset);

        var check = await _client.GetAsync($"/api/v1/auth/staff/password-links/{token}");
        Assert.Equal(HttpStatusCode.OK, check.StatusCode);
        var info = await Json(check);
        Assert.Equal("Reset", info.GetProperty("purpose").GetString());
        Assert.Equal(12, info.GetProperty("passwordMinLength").GetInt32());
        Assert.Contains("•••@", info.GetProperty("maskedEmail").GetString(), StringComparison.Ordinal);

        const string newPassword = "a brand new passphrase";
        var set = await _client.PostAsJsonAsync("/api/v1/auth/staff/password", new { token, newPassword });
        Assert.Equal(HttpStatusCode.NoContent, set.StatusCode);

        // Link is used up; the earlier session was ended; the lock was lifted; the new password works.
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/v1/auth/staff/password-links/{token}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.PostAsync("/api/v1/auth/refresh", null)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await StaffLoginAsync(staff.Email, Password)).StatusCode);
        _factory.Clock.Advance(TimeSpan.FromSeconds(61)); // one code per minute per phone
        Assert.Equal(HttpStatusCode.OK, (await StaffLoginAsync(staff.Email, newPassword)).StatusCode);

        // Neither the password nor the token reaches the logs or the audit trail.
        Assert.DoesNotContain(_factory.Logs.Lines, l => l.Contains(newPassword, StringComparison.Ordinal) || l.Contains(token, StringComparison.Ordinal));
        await _factory.WithDbAsync(async db =>
        {
            var entries = await db.Set<AuditLog>().Where(a => a.ActorUserId == staff.UserId).Select(a => a.AfterJson ?? "").ToListAsync();
            Assert.Contains(entries, e => e.Contains("sessionsEnded", StringComparison.Ordinal));
            Assert.DoesNotContain(entries, e => e.Contains(newPassword, StringComparison.Ordinal));
        });
    }

    [DatabaseFact]
    public async Task Short_password_is_refused()
    {
        var staff = await CreateStaffAsync(password: null, mustChangePassword: true);
        var token = await IssueLinkAsync(staff.UserId, StaffPasswordLinkPurpose.SetUp);

        var response = await _client.PostAsJsonAsync("/api/v1/auth/staff/password", new { token, newPassword = "elevenchars" });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("PASSWORD_POLICY", (await Json(response)).GetProperty("errors").GetProperty("newPassword")[0].GetString());
    }

    [DatabaseFact]
    public async Task Expired_and_replaced_links_do_not_work()
    {
        var staff = await CreateStaffAsync(password: null, mustChangePassword: true);
        var first = await IssueLinkAsync(staff.UserId, StaffPasswordLinkPurpose.SetUp);
        var second = await IssueLinkAsync(staff.UserId, StaffPasswordLinkPurpose.SetUp);

        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/v1/auth/staff/password-links/{first}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"/api/v1/auth/staff/password-links/{second}")).StatusCode);

        _factory.Clock.Advance(TimeSpan.FromHours(25));
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/v1/auth/staff/password-links/{second}")).StatusCode);
    }

    // ---------- first admin ----------

    [DatabaseFact]
    public async Task First_admin_setup_works_once()
    {
        // Make sure no other active staff manager exists inside this test's transaction.
        await _factory.WithDbAsync(async db =>
        {
            await db.Set<User>().Where(u => u.IsStaff && u.Status == UserStatus.Active)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.Status, UserStatus.Deactivated));
        });
        var phone = AuthApiFactory.RandomPhone();
        var email = $"first-{Guid.NewGuid():N}@example.com";

        StaffBootstrap.FirstAdminResult? result = null;
        await WithServiceAsync<StaffBootstrap>(async b => result = await b.CreateFirstAdminAsync("First Admin", email, phone, default));

        Assert.NotNull(result);
        Assert.Equal(HttpStatusCode.NoContent,
            (await _client.PostAsJsonAsync("/api/v1/auth/staff/password", new { token = result!.SetUpToken, newPassword = Password })).StatusCode);
        var challenge = await Json(await StaffLoginAsync(email, Password));
        var signedIn = await Json(await VerifyStaffAsync(challenge, _factory.Sms.LastCodeFor(phone)));
        var jwt = new JsonWebToken(signedIn.GetProperty("accessToken").GetString());
        Assert.Equal(25, jwt.Claims.Count(c => c.Type == "perm"));

        await WithServiceAsync<StaffBootstrap>(async b =>
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                b.CreateFirstAdminAsync("Second", $"second-{Guid.NewGuid():N}@example.com", AuthApiFactory.RandomPhone(), default)));
    }

    // ---------- helpers ----------

    private sealed record Staff(long UserId, string Email, string Phone);

    private async Task<Staff> CreateStaffAsync(string? password = Password, bool mustChangePassword = false,
        UserStatus status = UserStatus.Active, string[]? permissions = null)
    {
        var phone = AuthApiFactory.RandomPhone();
        var email = $"staff-{Guid.NewGuid():N}@example.com";
        long id = 0;
        await _factory.WithDbAsync(async db =>
        {
            var hasher = new PasswordHasher<User>();
            var granter = new User { Email = $"granter-{Guid.NewGuid():N}@example.com", IsStaff = true, Status = UserStatus.Active };
            var user = new User
            {
                Email = email, PhoneNumber = "+977" + phone, FullName = "Test Staff", IsStaff = true, Status = status,
                MustChangePassword = mustChangePassword,
            };
            if (password is not null)
            {
                user.PasswordHash = hasher.HashPassword(user, password);
            }

            db.AddRange(granter, user);
            await db.SaveChangesAsync();
            db.Add(new UserRole { UserId = user.Id, RoleId = RoleId.Admin, GrantedAtUtc = DateTime.UtcNow });
            foreach (var code in permissions ?? ["dashboard.view"])
            {
                var permissionId = await db.Set<Permission>().Where(p => p.Code == code).Select(p => p.Id).SingleAsync();
                db.Add(new StaffPermission { UserId = user.Id, PermissionId = permissionId, GrantedByUserId = granter.Id, GrantedAtUtc = DateTime.UtcNow });
            }

            await db.SaveChangesAsync();
            id = user.Id;
        });
        return new Staff(id, email, phone);
    }

    private async Task<string> IssueLinkAsync(long userId, StaffPasswordLinkPurpose purpose)
    {
        var token = Secrets.NewPasswordLinkToken();
        await _factory.WithDbAsync(async db =>
        {
            var issuer = new User { Email = $"issuer-{Guid.NewGuid():N}@example.com", IsStaff = true, Status = UserStatus.Active };
            db.Add(issuer);
            await db.SaveChangesAsync();
            db.Add(new StaffPasswordLink
            {
                UserId = userId, Purpose = purpose, TokenHash = Secrets.HashToken(token),
                ExpiresAtUtc = _factory.Clock.UtcNow.UtcDateTime.AddHours(24), IssuedByUserId = issuer.Id,
            });
            await db.SaveChangesAsync();
        });
        return token;
    }

    private async Task WithServiceAsync<T>(Func<T, Task> work) where T : notnull
    {
        using var scope = _factory.Services.CreateScope();
        await work(scope.ServiceProvider.GetRequiredService<T>());
    }

    private async Task AssertAuditAsync(long userId, string action, string result) =>
        await _factory.WithDbAsync(async db =>
            Assert.True(await db.Set<AuditLog>().AnyAsync(a => a.ActorUserId == userId && a.Action == action
                                                               && a.AfterJson!.Contains("\"" + result + "\"")),
                $"No audit entry {action} / {result}"));

    private Task<HttpResponseMessage> StaffLoginAsync(string email, string password) =>
        _client.PostAsJsonAsync("/api/v1/auth/staff/login", new { email, password });

    private Task<HttpResponseMessage> VerifyStaffAsync(JsonElement challenge, string code) =>
        _client.PostAsJsonAsync("/api/v1/auth/verify-otp", new
        {
            purpose = "StaffLogin", challengeId = challenge.GetProperty("challengeId").GetString(), code, app = "AdminWeb",
        });

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
}
