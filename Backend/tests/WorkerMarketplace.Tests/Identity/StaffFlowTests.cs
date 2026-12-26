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
/// Staff sign-in end to end on the real SQL Server: email and password, then a code sent to the phone.
/// Each test runs in its own rolled-back transaction.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class StaffFlowTests : IDisposable
{
    private const string Password = "correct horse battery";
    private const string WrongPassword = "wrong password!!";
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

        var passwordResponse = await StaffLoginAsync(staff.Email, Password);
        var challenge = await Json(passwordResponse);
        var passwordResponseText = await passwordResponse.Content.ReadAsStringAsync();
        var codeResponse = await VerifyStaffAsync(challenge, _factory.WhatsApp.LastCodeFor(staff.Phone));
        var tokens = await Json(codeResponse);

        Assert.Equal(HttpStatusCode.OK, passwordResponse.StatusCode);
        var challengeId = challenge.GetProperty("challengeId").GetString();
        Assert.StartsWith("ch_", challengeId, StringComparison.Ordinal);
        var expectedMask = $"+977 98XX-XXX-X{staff.Phone[^2..]}";
        Assert.Equal(expectedMask, challenge.GetProperty("maskedPhone").GetString());
        Assert.DoesNotContain(staff.Phone, passwordResponseText, StringComparison.Ordinal);

        Assert.Equal(HttpStatusCode.OK, codeResponse.StatusCode);
        Assert.Equal("Admin", tokens.GetProperty("user").GetProperty("activeRole").GetString());
        // The admin website keeps the refresh token in a cookie only.
        Assert.False(tokens.TryGetProperty("refreshToken", out _));

        var accessToken = tokens.GetProperty("accessToken").GetString();
        var jwt = new JsonWebToken(accessToken);
        var permissions = jwt.Claims.Where(c => c.Type == "perm").Select(c => c.Value).Order();
        Assert.Equal(["dashboard.view", "kyc.review"], permissions);
    }

    [DatabaseFact]
    public async Task Signed_in_staff_sees_own_permissions_and_both_steps_are_audited()
    {
        var staff = await CreateStaffAsync(permissions: ["dashboard.view", "kyc.review"]);
        var challenge = await Json(await StaffLoginAsync(staff.Email, Password));
        var tokens = await Json(await VerifyStaffAsync(challenge, _factory.WhatsApp.LastCodeFor(staff.Phone)));

        using var meRequest = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/me");
        meRequest.Headers.Authorization = new("Bearer", tokens.GetProperty("accessToken").GetString());
        var meResponse = await _client.SendAsync(meRequest);
        var me = await Json(meResponse);

        Assert.True(me.GetProperty("isStaff").GetBoolean());
        Assert.Equal(2, me.GetProperty("permissions").GetArrayLength());
        await AssertAuditAsync(staff.UserId, "auth.staff-password-check", "Success");
        await AssertAuditAsync(staff.UserId, "auth.staff-login", "Success");
    }

    [DatabaseFact]
    public async Task Every_password_step_failure_gives_the_same_answer()
    {
        var staff = await CreateStaffAsync();
        var closed = await CreateStaffAsync(status: UserStatus.Deactivated);
        var notSetUp = await CreateStaffAsync(password: null, mustChangePassword: true);
        var customerEmail = $"cust-{Guid.NewGuid():N}@example.com";
        await _factory.WithDbAsync(async db =>
        {
            var customer = new User
            {
                Email = customerEmail, PhoneNumber = "+977" + AuthApiFactory.RandomPhone(), Status = UserStatus.Active,
            };
            db.Add(customer);
            await db.SaveChangesAsync();
        });
        var attempts = new[]
        {
            (staff.Email, WrongPassword),
            ($"nobody-{Guid.NewGuid():N}@example.com", Password),
            (customerEmail, Password),
            (closed.Email, Password),
            (notSetUp.Email, Password),
        };

        var answers = new List<string>();
        foreach (var (email, password) in attempts)
        {
            var response = await StaffLoginAsync(email, password);
            var body = await Json(response);

            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            Assert.Equal("INVALID_CREDENTIALS", body.GetProperty("code").GetString());
            answers.Add(body.GetProperty("title").GetString() + "|" + body.GetProperty("type").GetString());
        }

        Assert.Single(answers.Distinct());
        Assert.Empty(_factory.WhatsApp.Codes);
    }

    [DatabaseFact]
    public async Task Five_wrong_passwords_lock_the_account_for_15_minutes()
    {
        var staff = await CreateStaffAsync();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var wrongResponse = await StaffLoginAsync(staff.Email, WrongPassword);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, wrongResponse.StatusCode);
        }

        // Even the right password is refused while the account is locked.
        var locked = await StaffLoginAsync(staff.Email, Password);

        Assert.Equal(HttpStatusCode.TooManyRequests, locked.StatusCode);
        Assert.True(locked.Headers.RetryAfter?.Delta > TimeSpan.FromMinutes(14));
        await AssertAuditAsync(staff.UserId, "auth.staff-password-check", "Lockout");
    }

    [DatabaseFact]
    public async Task Locked_account_opens_again_after_15_minutes()
    {
        var staff = await CreateStaffAsync();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await StaffLoginAsync(staff.Email, WrongPassword);
        }

        var locked = await StaffLoginAsync(staff.Email, Password);
        _factory.Clock.Advance(TimeSpan.FromMinutes(16));
        var afterLock = await StaffLoginAsync(staff.Email, Password);

        Assert.Equal(HttpStatusCode.TooManyRequests, locked.StatusCode);
        Assert.Equal(HttpStatusCode.OK, afterLock.StatusCode);
    }

    [DatabaseFact]
    public async Task Staff_code_is_accepted_only_on_the_admin_website()
    {
        var staff = await CreateStaffAsync();
        var challenge = await Json(await StaffLoginAsync(staff.Email, Password));

        var wrongApp = await _client.PostAsJsonAsync("/api/v1/auth/verify-otp", new
        {
            purpose = "StaffLogin",
            challengeId = challenge.GetProperty("challengeId").GetString(),
            code = _factory.WhatsApp.LastCodeFor(staff.Phone),
            app = "CustomerWeb",
        });

        Assert.Equal(HttpStatusCode.Forbidden, wrongApp.StatusCode);
    }

    [DatabaseFact]
    public async Task Wrong_staff_code_is_counted_and_audited()
    {
        var staff = await CreateStaffAsync();
        var challenge = await Json(await StaffLoginAsync(staff.Email, Password));
        var code = _factory.WhatsApp.LastCodeFor(staff.Phone);
        var wrongCode = code == "000000" ? "111111" : "000000";

        var wrong = await VerifyStaffAsync(challenge, wrongCode);
        var body = await Json(wrong);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, wrong.StatusCode);
        Assert.Equal(4, body.GetProperty("attemptsRemaining").GetInt32());
        await AssertAuditAsync(staff.UserId, "auth.staff-login", "Failure");
    }

    [DatabaseFact]
    public async Task Resend_uses_the_challenge_and_the_new_code_signs_in()
    {
        var staff = await CreateStaffAsync();
        var challenge = await Json(await StaffLoginAsync(staff.Email, Password));
        _factory.Clock.Advance(TimeSpan.FromSeconds(61));

        var resend = await _client.PostAsJsonAsync("/api/v1/auth/send-otp",
            new { purpose = "StaffLogin", challengeId = challenge.GetProperty("challengeId").GetString() });
        var verify = await VerifyStaffAsync(challenge, _factory.WhatsApp.LastCodeFor(staff.Phone));

        Assert.Equal(HttpStatusCode.Accepted, resend.StatusCode);
        Assert.Equal(HttpStatusCode.OK, verify.StatusCode);
    }

    [DatabaseFact]
    public async Task Resend_with_a_made_up_challenge_is_not_found()
    {
        const string forgedChallengeId = "ch_AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";

        var forged = await _client.PostAsJsonAsync("/api/v1/auth/send-otp",
            new { purpose = "StaffLogin", challengeId = forgedChallengeId });

        Assert.Equal(HttpStatusCode.NotFound, forged.StatusCode);
    }

    [DatabaseFact]
    public async Task Staff_session_ends_12_hours_after_sign_in_even_with_refreshes()
    {
        var staff = await CreateStaffAsync();
        var challenge = await Json(await StaffLoginAsync(staff.Email, Password));
        var signedIn = await Json(await VerifyStaffAsync(challenge, _factory.WhatsApp.LastCodeFor(staff.Phone)));
        var sessionEnd = signedIn.GetProperty("refreshTokenExpiresAtUtc").GetDateTime();

        // The refresh token travels in the cookie, so no body is sent.
        _factory.Clock.Advance(TimeSpan.FromHours(11));
        var refreshed = await _client.PostAsync("/api/v1/auth/refresh", null);
        var refreshedBody = await Json(refreshed);
        _factory.Clock.Advance(TimeSpan.FromHours(1.1));
        var afterSessionEnd = await _client.PostAsync("/api/v1/auth/refresh", null);

        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        Assert.Equal(sessionEnd, refreshedBody.GetProperty("refreshTokenExpiresAtUtc").GetDateTime());
        Assert.Equal(HttpStatusCode.Unauthorized, afterSessionEnd.StatusCode);
    }

    // ---------- password links ----------

    [DatabaseFact]
    public async Task Password_link_shows_what_it_is_for()
    {
        var staff = await CreateStaffAsync();
        var token = await IssueLinkAsync(staff.UserId, StaffPasswordLinkPurpose.Reset);

        var check = await _client.GetAsync(PasswordLinkUrl(token));
        var info = await Json(check);

        Assert.Equal(HttpStatusCode.OK, check.StatusCode);
        Assert.Equal("Reset", info.GetProperty("purpose").GetString());
        Assert.Equal(12, info.GetProperty("passwordMinLength").GetInt32());
        Assert.Contains("•••@", info.GetProperty("maskedEmail").GetString(), StringComparison.Ordinal);
    }

    [DatabaseFact]
    public async Task Password_link_sets_the_password_once_unlocks_the_account_and_ends_sessions()
    {
        var staff = await CreateStaffAsync();
        var challenge = await Json(await StaffLoginAsync(staff.Email, Password));
        var signIn = await VerifyStaffAsync(challenge, _factory.WhatsApp.LastCodeFor(staff.Phone));
        await LockAccountAsync(staff.UserId);
        var token = await IssueLinkAsync(staff.UserId, StaffPasswordLinkPurpose.Reset);
        const string newPassword = "a brand new passphrase";

        var set = await _client.PostAsJsonAsync("/api/v1/auth/staff/password", new { token, newPassword });

        Assert.Equal(HttpStatusCode.OK, signIn.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, set.StatusCode);

        // The link is used up and the earlier session has ended.
        var linkAgain = await _client.GetAsync(PasswordLinkUrl(token));
        var refresh = await _client.PostAsync("/api/v1/auth/refresh", null);
        Assert.Equal(HttpStatusCode.NotFound, linkAgain.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);

        // The old password no longer works; the lock was lifted, so the new one does.
        var oldPasswordLogin = await StaffLoginAsync(staff.Email, Password);
        _factory.Clock.Advance(TimeSpan.FromSeconds(61)); // one code per minute per phone
        var newPasswordLogin = await StaffLoginAsync(staff.Email, newPassword);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, oldPasswordLogin.StatusCode);
        Assert.Equal(HttpStatusCode.OK, newPasswordLogin.StatusCode);
    }

    [DatabaseFact]
    public async Task New_password_and_link_never_reach_the_logs_or_audit_trail()
    {
        var staff = await CreateStaffAsync();
        var challenge = await Json(await StaffLoginAsync(staff.Email, Password));
        await VerifyStaffAsync(challenge, _factory.WhatsApp.LastCodeFor(staff.Phone));
        var token = await IssueLinkAsync(staff.UserId, StaffPasswordLinkPurpose.Reset);
        const string newPassword = "a brand new passphrase";

        var set = await _client.PostAsJsonAsync("/api/v1/auth/staff/password", new { token, newPassword });

        Assert.Equal(HttpStatusCode.NoContent, set.StatusCode);
        Assert.DoesNotContain(_factory.Logs.Lines, line =>
            line.Contains(newPassword, StringComparison.Ordinal) || line.Contains(token, StringComparison.Ordinal));
        await _factory.WithDbAsync(async db =>
        {
            var entries = await db.Set<AuditLog>()
                .Where(a => a.ActorUserId == staff.UserId)
                .Select(a => a.AfterJson ?? "")
                .ToListAsync();
            Assert.Contains(entries, entry => entry.Contains("sessionsEnded", StringComparison.Ordinal));
            Assert.DoesNotContain(entries, entry => entry.Contains(newPassword, StringComparison.Ordinal));
        });
    }

    [DatabaseFact]
    public async Task Short_password_is_refused()
    {
        var staff = await CreateStaffAsync(password: null, mustChangePassword: true);
        var token = await IssueLinkAsync(staff.UserId, StaffPasswordLinkPurpose.SetUp);

        var response = await _client.PostAsJsonAsync("/api/v1/auth/staff/password",
            new { token, newPassword = "elevenchars" });
        var body = await Json(response);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("PASSWORD_POLICY", body.GetProperty("errors").GetProperty("newPassword")[0].GetString());
    }

    [DatabaseFact]
    public async Task Replaced_link_stops_working_and_new_link_expires_after_24_hours()
    {
        var staff = await CreateStaffAsync(password: null, mustChangePassword: true);
        var first = await IssueLinkAsync(staff.UserId, StaffPasswordLinkPurpose.SetUp);
        var second = await IssueLinkAsync(staff.UserId, StaffPasswordLinkPurpose.SetUp);

        var firstCheck = await _client.GetAsync(PasswordLinkUrl(first));
        var secondCheck = await _client.GetAsync(PasswordLinkUrl(second));
        _factory.Clock.Advance(TimeSpan.FromHours(25));
        var secondCheckLater = await _client.GetAsync(PasswordLinkUrl(second));

        Assert.Equal(HttpStatusCode.NotFound, firstCheck.StatusCode);
        Assert.Equal(HttpStatusCode.OK, secondCheck.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, secondCheckLater.StatusCode);
    }

    // ---------- first admin ----------

    [DatabaseFact]
    public async Task First_admin_setup_gives_an_admin_with_every_permission()
    {
        await DeactivateAllStaffAsync();
        var phone = AuthApiFactory.RandomPhone();
        var email = $"first-{Guid.NewGuid():N}@example.com";

        FirstAdminResult? result = null;
        await WithServiceAsync<FirstAdminSetup>(async setup =>
            result = await setup.CreateFirstAdminAsync("First Admin", email, phone, default));

        Assert.NotNull(result);
        var setPassword = await _client.PostAsJsonAsync("/api/v1/auth/staff/password",
            new { token = result!.SetUpToken, newPassword = Password });
        Assert.Equal(HttpStatusCode.NoContent, setPassword.StatusCode);

        var challenge = await Json(await StaffLoginAsync(email, Password));
        var signedIn = await Json(await VerifyStaffAsync(challenge, _factory.WhatsApp.LastCodeFor(phone)));
        var jwt = new JsonWebToken(signedIn.GetProperty("accessToken").GetString());
        Assert.Equal(25, jwt.Claims.Count(c => c.Type == "perm"));
    }

    [DatabaseFact]
    public async Task First_admin_setup_works_only_once()
    {
        await DeactivateAllStaffAsync();
        await WithServiceAsync<FirstAdminSetup>(setup => setup.CreateFirstAdminAsync(
            "First Admin", $"first-{Guid.NewGuid():N}@example.com", AuthApiFactory.RandomPhone(), default));

        await WithServiceAsync<FirstAdminSetup>(async setup =>
            await Assert.ThrowsAsync<InvalidOperationException>(() => setup.CreateFirstAdminAsync(
                "Second", $"second-{Guid.NewGuid():N}@example.com", AuthApiFactory.RandomPhone(), default)));
    }

    // ---------- helpers ----------

    private sealed record Staff(long UserId, string Email, string Phone);

    private async Task<Staff> CreateStaffAsync(string? password = Password, bool mustChangePassword = false,
        UserStatus status = UserStatus.Active, string[]? permissions = null)
    {
        var phone = AuthApiFactory.RandomPhone();
        var email = $"staff-{Guid.NewGuid():N}@example.com";
        long userId = 0;
        await _factory.WithDbAsync(async db =>
        {
            var hasher = new PasswordHasher<User>();
            var granter = new User
            {
                Email = $"granter-{Guid.NewGuid():N}@example.com", IsStaff = true, Status = UserStatus.Active,
            };
            var user = new User
            {
                Email = email,
                PhoneNumber = "+977" + phone,
                FullName = "Test Staff",
                IsStaff = true,
                Status = status,
                MustChangePassword = mustChangePassword,
            };
            if (password is not null)
            {
                user.PasswordHash = hasher.HashPassword(user, password);
            }

            db.AddRange(granter, user);
            await db.SaveChangesAsync();
            db.Add(new UserRole { UserId = user.Id, RoleId = RoleId.Admin, GrantedAt = DateTime.UtcNow });
            foreach (var code in permissions ?? ["dashboard.view"])
            {
                var permissionId = await db.Set<Permission>()
                    .Where(p => p.Code == code)
                    .Select(p => p.Id)
                    .SingleAsync();
                db.Add(new StaffPermission
                {
                    UserId = user.Id, PermissionId = permissionId, GrantedByUserId = granter.Id,
                    GrantedAt = DateTime.UtcNow,
                });
            }

            await db.SaveChangesAsync();
            userId = user.Id;
        });
        return new Staff(userId, email, phone);
    }

    private async Task<string> IssueLinkAsync(long userId, StaffPasswordLinkPurpose purpose)
    {
        var token = Secrets.NewPasswordLinkToken();
        await _factory.WithDbAsync(async db =>
        {
            var issuer = new User
            {
                Email = $"issuer-{Guid.NewGuid():N}@example.com", IsStaff = true, Status = UserStatus.Active,
            };
            db.Add(issuer);
            await db.SaveChangesAsync();
            db.Add(new StaffPasswordLink
            {
                UserId = userId,
                Purpose = purpose,
                TokenHash = Secrets.HashToken(token),
                ExpiresAt = _factory.Clock.UtcNow.UtcDateTime.AddHours(24),
                IssuedByUserId = issuer.Id,
            });
            await db.SaveChangesAsync();
        });
        return token;
    }

    private Task LockAccountAsync(long userId) =>
        _factory.WithDbAsync(async db =>
        {
            var user = await db.Set<User>().SingleAsync(u => u.Id == userId);
            user.LockedUntil = _factory.Clock.UtcNow.UtcDateTime.AddMinutes(10);
            await db.SaveChangesAsync();
        });

    /// <summary>First-admin setup only runs when no active staff exist, so hide them inside this transaction.</summary>
    private Task DeactivateAllStaffAsync() =>
        _factory.WithDbAsync(async db =>
        {
            await db.Set<User>()
                .Where(u => u.IsStaff && u.Status == UserStatus.Active)
                .ExecuteUpdateAsync(setters => setters.SetProperty(u => u.Status, UserStatus.Deactivated));
        });

    private async Task WithServiceAsync<T>(Func<T, Task> work) where T : notnull
    {
        using var scope = _factory.Services.CreateScope();
        await work(scope.ServiceProvider.GetRequiredService<T>());
    }

    private async Task AssertAuditAsync(long userId, string action, string result) =>
        await _factory.WithDbAsync(async db =>
        {
            var found = await db.Set<AuditLog>().AnyAsync(a =>
                a.ActorUserId == userId && a.Action == action && a.AfterJson!.Contains("\"" + result + "\""));
            Assert.True(found, $"No audit entry {action} / {result}");
        });

    private static string PasswordLinkUrl(string token) => $"/api/v1/auth/staff/password-links/{token}";

    private Task<HttpResponseMessage> StaffLoginAsync(string email, string password) =>
        _client.PostAsJsonAsync("/api/v1/auth/staff/login", new { email, password });

    private Task<HttpResponseMessage> VerifyStaffAsync(JsonElement challenge, string code) =>
        _client.PostAsJsonAsync("/api/v1/auth/verify-otp", new
        {
            purpose = "StaffLogin",
            challengeId = challenge.GetProperty("challengeId").GetString(),
            code,
            app = "AdminWeb",
        });

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
}
