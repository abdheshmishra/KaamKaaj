using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Tests.Database;

namespace WorkerMarketplace.Tests.Identity;

/// <summary>
/// Phone sign-in end to end, through HTTP, on the real SQL Server (tests from API_AUTH_CATALOG_PROVIDERS §1).
/// Each test gets its own rolled-back transaction.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class AuthFlowTests : IDisposable
{
    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public AuthFlowTests()
    {
        _factory = new AuthApiFactory(DatabaseFactAttribute.ConnectionString ?? "Data Source=(none)");
        _client = _factory.CreateHttpsClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    // ---------- send-otp ----------

    [DatabaseFact]
    public async Task New_and_existing_numbers_get_the_same_answer()
    {
        var existing = AuthApiFactory.RandomPhone();
        await SignInAsync(existing);
        _factory.Clock.Advance(TimeSpan.FromMinutes(2));

        var forExisting = await SendOtpAsync(existing);
        var forNew = await SendOtpAsync(AuthApiFactory.RandomPhone());

        Assert.Equal(HttpStatusCode.Accepted, forExisting.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, forNew.StatusCode);
        var a = await Json(forExisting);
        var b = await Json(forNew);
        Assert.Equal(PropertyNames(a), PropertyNames(b));
        Assert.Equal(6, b.GetProperty("codeLength").GetInt32());
    }

    [DatabaseFact]
    public async Task Invalid_phone_is_rejected()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/send-otp", new { purpose = "Login", phone = "12345" });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var body = await Json(response);
        Assert.Equal("VALIDATION_FAILED", body.GetProperty("code").GetString());
        Assert.Equal("PHONE_INVALID", body.GetProperty("errors").GetProperty("phone")[0].GetString());
    }

    [DatabaseFact]
    public async Task Second_request_within_60_seconds_is_rate_limited()
    {
        var phone = AuthApiFactory.RandomPhone();
        await SendOtpAsync(phone);
        _factory.Clock.Advance(TimeSpan.FromSeconds(20));

        var response = await SendOtpAsync(phone);

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.Equal("RATE_LIMITED", (await Json(response)).GetProperty("code").GetString());
        Assert.Equal(TimeSpan.FromSeconds(40), response.Headers.RetryAfter?.Delta);
    }

    [DatabaseFact]
    public async Task Sixth_request_in_an_hour_is_rate_limited()
    {
        var phone = AuthApiFactory.RandomPhone();
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.Accepted, (await SendOtpAsync(phone)).StatusCode);
            _factory.Clock.Advance(TimeSpan.FromSeconds(61));
        }

        var sixth = await SendOtpAsync(phone);

        Assert.Equal(HttpStatusCode.TooManyRequests, sixth.StatusCode);
        Assert.NotNull(sixth.Headers.RetryAfter?.Delta);
    }

    [DatabaseFact]
    public async Task Asking_again_makes_the_old_code_stop_working()
    {
        var phone = AuthApiFactory.RandomPhone();
        await SendOtpAsync(phone);
        var oldCode = _factory.Sms.LastCodeFor(phone);
        _factory.Clock.Advance(TimeSpan.FromSeconds(61));
        await SendOtpAsync(phone);
        var newCode = _factory.Sms.LastCodeFor(phone);

        if (oldCode != newCode)
        {
            var old = await VerifyAsync(phone, oldCode);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, old.StatusCode);
            Assert.Equal("OTP_INVALID", (await Json(old)).GetProperty("code").GetString());
        }

        Assert.Equal(HttpStatusCode.OK, (await VerifyAsync(phone, newCode)).StatusCode);
    }

    // ---------- verify-otp ----------

    [DatabaseFact]
    public async Task New_number_creates_a_customer_and_signs_in()
    {
        var phone = AuthApiFactory.RandomPhone();
        await SendOtpAsync(phone);

        var response = await VerifyAsync(phone, _factory.Sms.LastCodeFor(phone));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await Json(response);
        Assert.True(body.GetProperty("isNewUser").GetBoolean());
        Assert.StartsWith("rt_", body.GetProperty("refreshToken").GetString(), StringComparison.Ordinal);
        var user = body.GetProperty("user");
        Assert.Equal("PendingProfile", user.GetProperty("status").GetString());
        Assert.Equal("Customer", user.GetProperty("activeRole").GetString());
        Assert.Equal("Customer", user.GetProperty("roles")[0].GetProperty("role").GetString());

        await _factory.WithDbAsync(async db =>
        {
            var row = await db.Set<User>().SingleAsync(u => u.PhoneNumber == "+977" + phone);
            Assert.NotNull(row.PhoneVerifiedAtUtc);
            Assert.True(await db.Set<NotificationPreference>().AnyAsync(n => n.UserId == row.Id && !n.MarketingOptIn));
            // Only hashes are stored.
            var stored = await db.Set<RefreshToken>().SingleAsync(t => t.UserId == row.Id);
            Assert.Equal(32, stored.TokenHash.Length);
        });
    }

    [DatabaseFact]
    public async Task Existing_provider_starts_in_the_provider_role_in_the_provider_app()
    {
        var phone = AuthApiFactory.RandomPhone();
        await SignInAsync(phone);
        await _factory.WithDbAsync(async db =>
        {
            var user = await db.Set<User>().SingleAsync(u => u.PhoneNumber == "+977" + phone);
            db.Add(new UserRole { UserId = user.Id, RoleId = RoleId.IndividualWorker, GrantedAtUtc = DateTime.UtcNow });
            await db.SaveChangesAsync();
        });
        _factory.Clock.Advance(TimeSpan.FromMinutes(2));
        await SendOtpAsync(phone);

        var response = await VerifyAsync(phone, _factory.Sms.LastCodeFor(phone), app: "ProviderApp");

        var body = await Json(response);
        Assert.False(body.GetProperty("isNewUser").GetBoolean());
        Assert.Equal("IndividualWorker", body.GetProperty("user").GetProperty("activeRole").GetString());
    }

    [DatabaseFact]
    public async Task Wrong_code_counts_down_then_locks_the_code()
    {
        var phone = AuthApiFactory.RandomPhone();
        await SendOtpAsync(phone);
        var right = _factory.Sms.LastCodeFor(phone);
        var wrong = right == "000000" ? "111111" : "000000";

        var first = await VerifyAsync(phone, wrong);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, first.StatusCode);
        var firstBody = await Json(first);
        Assert.Equal("OTP_INVALID", firstBody.GetProperty("code").GetString());
        Assert.Equal(4, firstBody.GetProperty("attemptsRemaining").GetInt32());

        for (var i = 0; i < 3; i++)
        {
            await VerifyAsync(phone, wrong);
        }

        var fifth = await VerifyAsync(phone, wrong);
        Assert.Equal("OTP_ATTEMPTS_EXCEEDED", (await Json(fifth)).GetProperty("code").GetString());

        var afterLock = await VerifyAsync(phone, right);
        Assert.Equal("OTP_EXPIRED", (await Json(afterLock)).GetProperty("code").GetString());
    }

    [DatabaseFact]
    public async Task Code_older_than_five_minutes_has_expired()
    {
        var phone = AuthApiFactory.RandomPhone();
        await SendOtpAsync(phone);
        _factory.Clock.Advance(TimeSpan.FromSeconds(301));

        var response = await VerifyAsync(phone, _factory.Sms.LastCodeFor(phone));

        Assert.Equal("OTP_EXPIRED", (await Json(response)).GetProperty("code").GetString());
    }

    [DatabaseFact]
    public async Task Code_cannot_be_used_twice()
    {
        var phone = AuthApiFactory.RandomPhone();
        await SendOtpAsync(phone);
        var code = _factory.Sms.LastCodeFor(phone);
        Assert.Equal(HttpStatusCode.OK, (await VerifyAsync(phone, code)).StatusCode);

        var again = await VerifyAsync(phone, code);

        Assert.Equal("OTP_EXPIRED", (await Json(again)).GetProperty("code").GetString());
    }

    [DatabaseFact]
    public async Task Another_phones_code_does_not_work()
    {
        var mine = AuthApiFactory.RandomPhone();
        var other = AuthApiFactory.RandomPhone();
        await SendOtpAsync(mine);
        await SendOtpAsync(other);

        var response = await VerifyAsync(mine, _factory.Sms.LastCodeFor(other));

        // Codes are bound to the phone: either "not correct" or (by 1-in-a-million chance) identical digits.
        if (_factory.Sms.LastCodeFor(other) != _factory.Sms.LastCodeFor(mine))
        {
            Assert.Equal("OTP_INVALID", (await Json(response)).GetProperty("code").GetString());
        }
    }

    [DatabaseFact]
    public async Task Admin_web_is_refused_for_phone_sign_in()
    {
        var phone = AuthApiFactory.RandomPhone();
        await SendOtpAsync(phone);

        var response = await VerifyAsync(phone, _factory.Sms.LastCodeFor(phone), app: "AdminWeb");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [DatabaseFact]
    public async Task Closed_account_cannot_sign_in()
    {
        var phone = AuthApiFactory.RandomPhone();
        await _factory.WithDbAsync(async db =>
        {
            db.Add(new User { PhoneNumber = "+977" + phone, Status = UserStatus.Deactivated });
            await db.SaveChangesAsync();
        });
        await SendOtpAsync(phone);

        var response = await VerifyAsync(phone, _factory.Sms.LastCodeFor(phone));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("ACCOUNT_DEACTIVATED", (await Json(response)).GetProperty("code").GetString());
    }

    [DatabaseFact]
    public async Task Codes_never_appear_in_responses_or_logs()
    {
        var phone = AuthApiFactory.RandomPhone();
        var sent = await SendOtpAsync(phone);
        var code = _factory.Sms.LastCodeFor(phone);
        var wrong = await VerifyAsync(phone, code == "000000" ? "111111" : "000000");
        var ok = await VerifyAsync(phone, code);

        foreach (var response in new[] { sent, wrong, ok })
        {
            Assert.DoesNotContain(code, await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }

        Assert.NotEmpty(_factory.Logs.Lines);
        Assert.DoesNotContain(_factory.Logs.Lines, line => line.Contains(code, StringComparison.Ordinal));
        // A wrong code is an expected answer, not a crash.
        Assert.DoesNotContain(_factory.Logs.Lines, line => line.Contains("unhandled exception", StringComparison.OrdinalIgnoreCase));
    }

    // ---------- web cookie, refresh, logout, me ----------

    [DatabaseFact]
    public async Task Web_app_gets_the_refresh_token_only_as_a_secure_cookie()
    {
        var phone = AuthApiFactory.RandomPhone();
        await SendOtpAsync(phone);

        var response = await VerifyAsync(phone, _factory.Sms.LastCodeFor(phone), app: "CustomerWeb");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False((await Json(response)).TryGetProperty("refreshToken", out _));
        var cookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("rt=", StringComparison.Ordinal))
            .ToUpperInvariant();
        Assert.Contains("HTTPONLY", cookie, StringComparison.Ordinal);
        Assert.Contains("SECURE", cookie, StringComparison.Ordinal);
        Assert.Contains("SAMESITE=STRICT", cookie, StringComparison.Ordinal);
        Assert.Contains("PATH=/API/V1/AUTH", cookie, StringComparison.Ordinal);

        // The cookie is sent automatically; refresh works with an empty body.
        var refreshed = await _client.PostAsync("/api/v1/auth/refresh", null);
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        Assert.False((await Json(refreshed)).TryGetProperty("refreshToken", out _));
    }

    [DatabaseFact]
    public async Task Refresh_rotates_and_reuse_ends_the_whole_session()
    {
        var first = await SignInAsync(AuthApiFactory.RandomPhone());
        var oldToken = first.GetProperty("refreshToken").GetString();

        var rotated = await RefreshAsync(oldToken);
        Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);
        var newToken = (await Json(rotated)).GetProperty("refreshToken").GetString();
        Assert.NotEqual(oldToken, newToken);

        // Using the old token again = possible theft: refused, and the newest token stops working too.
        var reuse = await RefreshAsync(oldToken);
        Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);
        Assert.Equal("UNAUTHENTICATED", (await Json(reuse)).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(newToken)).StatusCode);
    }

    [DatabaseFact]
    public async Task Expired_or_unknown_refresh_tokens_are_refused()
    {
        var first = await SignInAsync(AuthApiFactory.RandomPhone());
        _factory.Clock.Advance(TimeSpan.FromDays(31));

        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(first.GetProperty("refreshToken").GetString())).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync("rt_not-a-real-token")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.PostAsync("/api/v1/auth/refresh", null)).StatusCode);
    }

    [DatabaseFact]
    public async Task Logout_ends_this_session_only()
    {
        var phone = AuthApiFactory.RandomPhone();
        var deviceA = await SignInAsync(phone);
        _factory.Clock.Advance(TimeSpan.FromMinutes(2));
        var deviceB = await SignInAsync(phone);

        using var logout = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/logout");
        logout.Headers.Authorization = Bearer(deviceA);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.SendAsync(logout)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(deviceA.GetProperty("refreshToken").GetString())).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(deviceB.GetProperty("refreshToken").GetString())).StatusCode);

        // Logging out twice is harmless.
        using var again = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/logout");
        again.Headers.Authorization = Bearer(deviceA);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.SendAsync(again)).StatusCode);
    }

    [DatabaseFact]
    public async Task Me_needs_a_token_and_returns_only_my_account()
    {
        var anonymous = await _client.GetAsync("/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal("UNAUTHENTICATED", (await Json(anonymous)).GetProperty("code").GetString());

        var phone = AuthApiFactory.RandomPhone();
        var signedIn = await SignInAsync(phone);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/me");
        request.Headers.Authorization = Bearer(signedIn);
        var me = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        var body = await Json(me);
        Assert.Equal("+977" + phone, body.GetProperty("phone").GetString());
        Assert.Equal(signedIn.GetProperty("user").GetProperty("userId").GetString(), body.GetProperty("userId").GetString());
        Assert.Equal("Customer", body.GetProperty("activeRole").GetString());
        Assert.False(body.GetProperty("profileComplete").GetBoolean());
    }

    [DatabaseFact]
    public async Task Expired_access_token_says_token_expired()
    {
        _factory.Clock.UtcNow = DateTimeOffset.UtcNow.AddMinutes(-30); // token issued 30 minutes ago
        var signedIn = await SignInAsync(AuthApiFactory.RandomPhone());

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/me");
        request.Headers.Authorization = Bearer(signedIn);
        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("TOKEN_EXPIRED", (await Json(response)).GetProperty("code").GetString());
    }

    // ---------- helpers ----------

    private Task<HttpResponseMessage> SendOtpAsync(string phone) =>
        _client.PostAsJsonAsync("/api/v1/auth/send-otp", new { purpose = "Login", phone });

    private Task<HttpResponseMessage> VerifyAsync(string phone, string code, string app = "CustomerApp") =>
        _client.PostAsJsonAsync("/api/v1/auth/verify-otp",
            new { purpose = "Login", phone, code, app, deviceName = "Test phone", platform = "android" });

    private Task<HttpResponseMessage> RefreshAsync(string? token) =>
        _client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = token });

    private async Task<JsonElement> SignInAsync(string phone)
    {
        Assert.Equal(HttpStatusCode.Accepted, (await SendOtpAsync(phone)).StatusCode);
        var response = await VerifyAsync(phone, _factory.Sms.LastCodeFor(phone));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await Json(response);
    }

    private static AuthenticationHeaderValue Bearer(JsonElement tokens) =>
        new("Bearer", tokens.GetProperty("accessToken").GetString());

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    private static List<string> PropertyNames(JsonElement e) => e.EnumerateObject().Select(p => p.Name).ToList();
}
