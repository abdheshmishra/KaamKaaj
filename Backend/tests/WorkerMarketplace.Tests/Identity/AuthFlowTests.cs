using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Tests.Database;

namespace WorkerMarketplace.Tests.Identity;

/// <summary>
/// Phone sign-in end to end, through HTTP, on the real SQL Server.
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
        var existingPhone = AuthApiFactory.RandomPhone();
        await SignInAsync(existingPhone);
        _factory.Clock.Advance(TimeSpan.FromMinutes(2));

        var forExisting = await SendOtpAsync(existingPhone);
        var forNew = await SendOtpAsync(AuthApiFactory.RandomPhone());

        Assert.Equal(HttpStatusCode.Accepted, forExisting.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, forNew.StatusCode);
        var existingBody = await Json(forExisting);
        var newBody = await Json(forNew);
        Assert.Equal(PropertyNames(existingBody), PropertyNames(newBody));
        Assert.Equal(6, newBody.GetProperty("codeLength").GetInt32());
    }

    [DatabaseFact]
    public async Task Invalid_phone_is_rejected()
    {
        var request = new { purpose = "Login", phone = "12345" };

        var response = await _client.PostAsJsonAsync("/api/v1/auth/send-otp", request);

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
        Assert.Equal("RATE_LIMITED", await ErrorCode(response));
        Assert.Equal(TimeSpan.FromSeconds(40), response.Headers.RetryAfter?.Delta);
    }

    [DatabaseFact]
    public async Task Sixth_request_in_an_hour_is_rate_limited()
    {
        var phone = AuthApiFactory.RandomPhone();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var allowed = await SendOtpAsync(phone);
            Assert.Equal(HttpStatusCode.Accepted, allowed.StatusCode);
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
        var oldCode = _factory.WhatsApp.LastCodeFor(phone);
        _factory.Clock.Advance(TimeSpan.FromSeconds(61));
        await SendOtpAsync(phone);
        var newCode = _factory.WhatsApp.LastCodeFor(phone);

        if (oldCode != newCode)
        {
            var withOldCode = await VerifyAsync(phone, oldCode);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, withOldCode.StatusCode);
            Assert.Equal("OTP_INVALID", await ErrorCode(withOldCode));
        }

        var withNewCode = await VerifyAsync(phone, newCode);

        Assert.Equal(HttpStatusCode.OK, withNewCode.StatusCode);
    }

    /// <summary>The trial server's fixed code (D-134): it signs in, and the message goes the SMS way, to the file.</summary>
    [DatabaseFact]
    public async Task Trial_server_code_signs_in_and_other_codes_do_not()
    {
        using var factory = new AuthApiFactory(DatabaseFactAttribute.ConnectionString!);
        factory.Settings["Otp:TestCode"] = "123456";
        factory.Settings["Otp:Channel"] = "Sms";
        using var client = factory.CreateHttpsClient();
        var phone = AuthApiFactory.RandomPhone();
        Task<HttpResponseMessage> Verify(string code) => client.PostAsJsonAsync("/api/v1/auth/verify-otp",
            new { purpose = "Login", phone, code, app = "CustomerApp", deviceName = "Test phone", platform = "android" });

        var beforeSending = await Verify("123456");
        await client.PostAsJsonAsync("/api/v1/auth/send-otp", new { purpose = "Login", phone });
        var wrong = await Verify("654321");
        var right = await Verify("123456");

        Assert.NotEqual(HttpStatusCode.OK, beforeSending.StatusCode);
        Assert.NotEqual(HttpStatusCode.OK, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.OK, right.StatusCode);
        Assert.Equal("123456", factory.Sms.LastCodeFor(phone));
    }

    // ---------- verify-otp ----------

    [DatabaseFact]
    public async Task New_number_creates_a_customer_and_signs_in()
    {
        var phone = AuthApiFactory.RandomPhone();
        await SendOtpAsync(phone);

        var response = await VerifyAsync(phone, _factory.WhatsApp.LastCodeFor(phone));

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
            Assert.NotNull(row.PhoneVerifiedAt);
            var hasPreferences = await db.Set<NotificationPreference>()
                .AnyAsync(n => n.UserId == row.Id && !n.MarketingOptIn);
            Assert.True(hasPreferences);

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
            db.Add(new UserRole { UserId = user.Id, RoleId = RoleId.IndividualWorker, GrantedAt = DateTime.UtcNow });
            await db.SaveChangesAsync();
        });
        _factory.Clock.Advance(TimeSpan.FromMinutes(2));
        await SendOtpAsync(phone);

        var response = await VerifyAsync(phone, _factory.WhatsApp.LastCodeFor(phone), app: "ProviderApp");

        var body = await Json(response);
        Assert.False(body.GetProperty("isNewUser").GetBoolean());
        Assert.Equal("IndividualWorker", body.GetProperty("user").GetProperty("activeRole").GetString());
    }

    [DatabaseFact]
    public async Task Wrong_code_counts_down_then_locks_the_code()
    {
        var phone = AuthApiFactory.RandomPhone();
        await SendOtpAsync(phone);
        var rightCode = _factory.WhatsApp.LastCodeFor(phone);
        var wrongCode = rightCode == "000000" ? "111111" : "000000";

        var first = await VerifyAsync(phone, wrongCode);
        for (var attempt = 0; attempt < 3; attempt++)
        {
            await VerifyAsync(phone, wrongCode);
        }

        var fifth = await VerifyAsync(phone, wrongCode);
        var afterLock = await VerifyAsync(phone, rightCode);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, first.StatusCode);
        var firstBody = await Json(first);
        Assert.Equal("OTP_INVALID", firstBody.GetProperty("code").GetString());
        Assert.Equal(4, firstBody.GetProperty("attemptsRemaining").GetInt32());
        Assert.Equal("OTP_ATTEMPTS_EXCEEDED", await ErrorCode(fifth));
        Assert.Equal("OTP_EXPIRED", await ErrorCode(afterLock));
    }

    [DatabaseFact]
    public async Task Code_older_than_five_minutes_has_expired()
    {
        var phone = AuthApiFactory.RandomPhone();
        await SendOtpAsync(phone);
        _factory.Clock.Advance(TimeSpan.FromSeconds(301));

        var response = await VerifyAsync(phone, _factory.WhatsApp.LastCodeFor(phone));

        Assert.Equal("OTP_EXPIRED", await ErrorCode(response));
    }

    [DatabaseFact]
    public async Task Code_cannot_be_used_twice()
    {
        var phone = AuthApiFactory.RandomPhone();
        await SendOtpAsync(phone);
        var code = _factory.WhatsApp.LastCodeFor(phone);
        var firstUse = await VerifyAsync(phone, code);
        Assert.Equal(HttpStatusCode.OK, firstUse.StatusCode);

        var secondUse = await VerifyAsync(phone, code);

        Assert.Equal("OTP_EXPIRED", await ErrorCode(secondUse));
    }

    [DatabaseFact]
    public async Task Another_phones_code_does_not_work()
    {
        var myPhone = AuthApiFactory.RandomPhone();
        var otherPhone = AuthApiFactory.RandomPhone();
        await SendOtpAsync(myPhone);
        await SendOtpAsync(otherPhone);

        var response = await VerifyAsync(myPhone, _factory.WhatsApp.LastCodeFor(otherPhone));

        // Codes are bound to the phone: either "not correct" or (by 1-in-a-million chance) identical digits.
        if (_factory.WhatsApp.LastCodeFor(otherPhone) != _factory.WhatsApp.LastCodeFor(myPhone))
        {
            Assert.Equal("OTP_INVALID", await ErrorCode(response));
        }
    }

    [DatabaseFact]
    public async Task Admin_web_is_refused_for_phone_sign_in()
    {
        var phone = AuthApiFactory.RandomPhone();
        await SendOtpAsync(phone);

        var response = await VerifyAsync(phone, _factory.WhatsApp.LastCodeFor(phone), app: "AdminWeb");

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

        var response = await VerifyAsync(phone, _factory.WhatsApp.LastCodeFor(phone));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("ACCOUNT_DEACTIVATED", await ErrorCode(response));
    }

    [DatabaseFact]
    public async Task Codes_never_appear_in_responses_or_logs()
    {
        var phone = AuthApiFactory.RandomPhone();

        var sent = await SendOtpAsync(phone);
        var code = _factory.WhatsApp.LastCodeFor(phone);
        var wrong = await VerifyAsync(phone, code == "000000" ? "111111" : "000000");
        var signedIn = await VerifyAsync(phone, code);

        foreach (var response in new[] { sent, wrong, signedIn })
        {
            var text = await response.Content.ReadAsStringAsync();
            Assert.DoesNotContain(code, text, StringComparison.Ordinal);
        }

        var logLines = _factory.Logs.Lines;
        Assert.NotEmpty(logLines);
        Assert.DoesNotContain(logLines, line => line.Contains(code, StringComparison.Ordinal));
        // A wrong code is an expected answer, not a crash.
        Assert.DoesNotContain(logLines,
            line => line.Contains("unhandled exception", StringComparison.OrdinalIgnoreCase));
    }

    // ---------- web cookie, refresh, logout, me ----------

    [DatabaseFact]
    public async Task Web_app_gets_the_refresh_token_only_as_a_secure_cookie()
    {
        var phone = AuthApiFactory.RandomPhone();
        await SendOtpAsync(phone);

        var response = await VerifyAsync(phone, _factory.WhatsApp.LastCodeFor(phone), app: "CustomerWeb");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False((await Json(response)).TryGetProperty("refreshToken", out _));
        var cookie = response.Headers.GetValues("Set-Cookie")
            .Single(c => c.StartsWith("rt=", StringComparison.Ordinal))
            .ToUpperInvariant();
        Assert.Contains("HTTPONLY", cookie, StringComparison.Ordinal);
        Assert.Contains("SECURE", cookie, StringComparison.Ordinal);
        Assert.Contains("SAMESITE=STRICT", cookie, StringComparison.Ordinal);
        Assert.Contains("PATH=/API/V1/AUTH", cookie, StringComparison.Ordinal);
    }

    [DatabaseFact]
    public async Task Web_app_can_refresh_with_the_cookie_and_an_empty_body()
    {
        var phone = AuthApiFactory.RandomPhone();
        await SendOtpAsync(phone);
        var signIn = await VerifyAsync(phone, _factory.WhatsApp.LastCodeFor(phone), app: "CustomerWeb");
        Assert.Equal(HttpStatusCode.OK, signIn.StatusCode);

        // The cookie is sent automatically by the client.
        var refreshed = await _client.PostAsync("/api/v1/auth/refresh", null);

        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        Assert.False((await Json(refreshed)).TryGetProperty("refreshToken", out _));
    }

    [DatabaseFact]
    public async Task Refresh_gives_a_new_token_each_time()
    {
        var signedIn = await SignInAsync(AuthApiFactory.RandomPhone());
        var oldToken = signedIn.GetProperty("refreshToken").GetString();

        var rotated = await RefreshAsync(oldToken);

        Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);
        var newToken = (await Json(rotated)).GetProperty("refreshToken").GetString();
        Assert.NotEqual(oldToken, newToken);
    }

    [DatabaseFact]
    public async Task Reusing_an_old_refresh_token_ends_the_whole_session()
    {
        var signedIn = await SignInAsync(AuthApiFactory.RandomPhone());
        var oldToken = signedIn.GetProperty("refreshToken").GetString();
        var rotated = await RefreshAsync(oldToken);
        Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);
        var newToken = (await Json(rotated)).GetProperty("refreshToken").GetString();
        _factory.Clock.Advance(TimeSpan.FromSeconds(31)); // past the grace period (D-074)

        // Using the old token again means it may have been stolen: refused, and the newest token stops working too.
        var reuse = await RefreshAsync(oldToken);
        var withNewToken = await RefreshAsync(newToken);

        Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);
        Assert.Equal("UNAUTHENTICATED", await ErrorCode(reuse));
        Assert.Equal(HttpStatusCode.Unauthorized, withNewToken.StatusCode);
    }

    [DatabaseFact]
    public async Task A_refresh_whose_reply_was_lost_can_be_repeated_for_a_few_seconds()
    {
        // The browser reloaded mid-refresh: the API replaced the token, but the new one never arrived (D-074).
        var signedIn = await SignInAsync(AuthApiFactory.RandomPhone());
        var oldToken = signedIn.GetProperty("refreshToken").GetString();
        var lost = await RefreshAsync(oldToken);
        Assert.Equal(HttpStatusCode.OK, lost.StatusCode);
        _factory.Clock.Advance(TimeSpan.FromSeconds(10));

        // Sending the old token again within the grace period gives new tokens; the session goes on.
        var again = await RefreshAsync(oldToken);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        var newest = (await Json(again)).GetProperty("refreshToken").GetString();
        var next = await RefreshAsync(newest);
        Assert.Equal(HttpStatusCode.OK, next.StatusCode);

        // Later, the same old token counts as stolen: the whole session ends, including the newest token.
        _factory.Clock.Advance(TimeSpan.FromSeconds(31));
        var stolen = await RefreshAsync(oldToken);
        var afterTheft = await RefreshAsync((await Json(next)).GetProperty("refreshToken").GetString());
        Assert.Equal(HttpStatusCode.Unauthorized, stolen.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, afterTheft.StatusCode);
    }

    [DatabaseFact]
    public async Task Expired_or_unknown_refresh_tokens_are_refused()
    {
        var signedIn = await SignInAsync(AuthApiFactory.RandomPhone());
        _factory.Clock.Advance(TimeSpan.FromDays(31));

        var expired = await RefreshAsync(signedIn.GetProperty("refreshToken").GetString());
        var unknown = await RefreshAsync("rt_not-a-real-token");
        var missing = await _client.PostAsync("/api/v1/auth/refresh", null);

        Assert.Equal(HttpStatusCode.Unauthorized, expired.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, missing.StatusCode);
    }

    [DatabaseFact]
    public async Task Logout_ends_this_session_only()
    {
        var phone = AuthApiFactory.RandomPhone();
        var deviceA = await SignInAsync(phone);
        _factory.Clock.Advance(TimeSpan.FromMinutes(2));
        var deviceB = await SignInAsync(phone);

        var logout = await LogoutAsync(deviceA);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        var refreshA = await RefreshAsync(deviceA.GetProperty("refreshToken").GetString());
        var refreshB = await RefreshAsync(deviceB.GetProperty("refreshToken").GetString());
        Assert.Equal(HttpStatusCode.Unauthorized, refreshA.StatusCode);
        Assert.Equal(HttpStatusCode.OK, refreshB.StatusCode);
    }

    [DatabaseFact]
    public async Task Logging_out_twice_is_harmless()
    {
        var signedIn = await SignInAsync(AuthApiFactory.RandomPhone());
        var first = await LogoutAsync(signedIn);
        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);

        var second = await LogoutAsync(signedIn);

        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
    }

    [DatabaseFact]
    public async Task Me_without_a_token_is_refused()
    {
        var response = await _client.GetAsync("/api/v1/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("UNAUTHENTICATED", await ErrorCode(response));
    }

    [DatabaseFact]
    public async Task Me_returns_only_my_account()
    {
        var phone = AuthApiFactory.RandomPhone();
        var signedIn = await SignInAsync(phone);

        var response = await MeAsync(signedIn);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await Json(response);
        var expectedUserId = signedIn.GetProperty("user").GetProperty("userId").GetString();
        Assert.Equal("+977" + phone, body.GetProperty("phone").GetString());
        Assert.Equal(expectedUserId, body.GetProperty("userId").GetString());
        Assert.Equal("Customer", body.GetProperty("activeRole").GetString());
        Assert.False(body.GetProperty("profileComplete").GetBoolean());
    }

    [DatabaseFact]
    public async Task Expired_access_token_says_token_expired()
    {
        // The token is issued 30 minutes ago, so it has already run out.
        _factory.Clock.UtcNow = DateTimeOffset.UtcNow.AddMinutes(-30);
        var signedIn = await SignInAsync(AuthApiFactory.RandomPhone());

        var response = await MeAsync(signedIn);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("TOKEN_EXPIRED", await ErrorCode(response));
    }

    // ---------- helpers ----------

    private Task<HttpResponseMessage> SendOtpAsync(string phone) =>
        _client.PostAsJsonAsync("/api/v1/auth/send-otp", new { purpose = "Login", phone });

    private Task<HttpResponseMessage> VerifyAsync(string phone, string code, string app = "CustomerApp") =>
        _client.PostAsJsonAsync("/api/v1/auth/verify-otp",
            new { purpose = "Login", phone, code, app, deviceName = "Test phone", platform = "android" });

    private Task<HttpResponseMessage> RefreshAsync(string? token) =>
        _client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = token });

    private async Task<HttpResponseMessage> LogoutAsync(JsonElement tokens)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/logout");
        request.Headers.Authorization = Bearer(tokens);
        return await _client.SendAsync(request);
    }

    private async Task<HttpResponseMessage> MeAsync(JsonElement tokens)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/me");
        request.Headers.Authorization = Bearer(tokens);
        return await _client.SendAsync(request);
    }

    private async Task<JsonElement> SignInAsync(string phone)
    {
        var sent = await SendOtpAsync(phone);
        Assert.Equal(HttpStatusCode.Accepted, sent.StatusCode);

        var response = await VerifyAsync(phone, _factory.WhatsApp.LastCodeFor(phone));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await Json(response);
    }

    private static AuthenticationHeaderValue Bearer(JsonElement tokens) =>
        new("Bearer", tokens.GetProperty("accessToken").GetString());

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    private static async Task<string?> ErrorCode(HttpResponseMessage response) =>
        (await Json(response)).GetProperty("code").GetString();

    private static List<string> PropertyNames(JsonElement element) =>
        element.EnumerateObject().Select(property => property.Name).ToList();
}
