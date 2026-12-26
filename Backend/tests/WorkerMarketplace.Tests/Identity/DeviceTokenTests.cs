using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Tests.Database;

namespace WorkerMarketplace.Tests.Identity;

/// <summary>PUT /me/device-tokens and POST /me/device-tokens/disable (step 7.6, FR-NOT-002), on the real database.</summary>
[Collection(DatabaseCollection.Name)]
public sealed class DeviceTokenTests : IDisposable
{
    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public DeviceTokenTests()
    {
        _factory = new AuthApiFactory(DatabaseFactAttribute.ConnectionString ?? "Data Source=(none)");
        _client = _factory.CreateHttpsClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [DatabaseFact]
    public async Task Registering_stores_the_phone_and_registering_again_keeps_one_row()
    {
        var me = await SignInAsync(AuthApiFactory.RandomPhone(), "ProviderApp");
        var token = NewToken();

        var first = await RegisterAsync(me, token);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var body = await Json(first);
        Assert.True(body.GetProperty("registered").GetBoolean());
        _factory.Clock.Advance(TimeSpan.FromSeconds(20));
        var again = await RegisterAsync(me, token);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);

        var rows = await _factory.WithDbValueAsync(db => db.Set<DeviceToken>().Where(d => d.Token == token).ToListAsync());
        var row = Assert.Single(rows);
        Assert.Equal(await UserIdAsync(me), row.UserId);
        Assert.Equal(ClientApp.ProviderApp, row.App);
        Assert.Equal("android", row.Platform);
        Assert.NotNull(row.SessionId);
        Assert.Null(row.DisabledAt);
        Assert.Equal(_factory.Clock.UtcNow.UtcDateTime, row.LastSeenAt, TimeSpan.FromSeconds(1));
    }

    [DatabaseFact]
    public async Task The_app_is_taken_from_the_session_not_the_body()
    {
        var me = await SignInAsync(AuthApiFactory.RandomPhone(), "CustomerApp");
        var token = NewToken();

        var response = await RegisterAsync(me, token, app: "ProviderApp");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var app = await _factory.WithDbValueAsync(db => db.Set<DeviceToken>().Where(d => d.Token == token)
            .Select(d => d.App).SingleAsync());
        Assert.Equal(ClientApp.CustomerApp, app);
    }

    [DatabaseFact]
    public async Task A_phone_that_changes_hands_belongs_to_the_new_person_only()
    {
        var token = NewToken();
        var first = await SignInAsync(AuthApiFactory.RandomPhone(), "CustomerApp");
        await RegisterAsync(first, token);
        var second = await SignInAsync(AuthApiFactory.RandomPhone(), "CustomerApp");

        await RegisterAsync(second, token);

        var owner = await _factory.WithDbValueAsync(db => db.Set<DeviceToken>().Where(d => d.Token == token)
            .Select(d => d.UserId).SingleAsync());
        Assert.Equal(await UserIdAsync(second), owner);
        var disable = await DisableAsync(first, token);
        Assert.Equal(HttpStatusCode.NotFound, disable.StatusCode);
    }

    [DatabaseFact]
    public async Task Bad_registrations_are_refused()
    {
        var me = await SignInAsync(AuthApiFactory.RandomPhone(), "CustomerApp");

        var tooLong = await RegisterAsync(me, new string('x', 513));
        var badPlatform = await RegisterAsync(me, NewToken(), platform: "windows");
        using var anonymous = new HttpRequestMessage(HttpMethod.Put, "/api/v1/me/device-tokens")
        {
            Content = JsonContent.Create(new { token = NewToken(), platform = "android", app = "CustomerApp" }),
        };
        var signedOut = await _client.SendAsync(anonymous);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, tooLong.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badPlatform.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, signedOut.StatusCode);
    }

    [DatabaseFact]
    public async Task Turning_push_off_stops_messages_and_can_be_repeated()
    {
        var me = await SignInAsync(AuthApiFactory.RandomPhone(), "CustomerApp");
        var token = NewToken();
        await RegisterAsync(me, token);

        var first = await DisableAsync(me, token);
        var second = await DisableAsync(me, token);
        var sent = await SendTestAsync(await UserIdAsync(me));

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
        Assert.Equal(0, sent.Accepted);
        Assert.Empty(_factory.Push.Sent);
        var unknown = await DisableAsync(me, NewToken());
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [DatabaseFact]
    public async Task Signing_out_turns_push_off_for_that_phone_only()
    {
        var phone = AuthApiFactory.RandomPhone();
        // A second code may be asked for a minute later. The first phone signs in two minutes "ago", so the clock can
        // come back to now (a clock ahead of real time would make the new access token look issued in the future).
        _factory.Clock.Advance(TimeSpan.FromMinutes(-2));
        var phoneA = await SignInAsync(phone, "CustomerApp");
        _factory.Clock.Advance(TimeSpan.FromMinutes(2));
        var phoneB = await SignInAsync(phone, "CustomerApp");
        var tokenA = NewToken();
        var tokenB = NewToken();
        Assert.Equal(HttpStatusCode.OK, (await RegisterAsync(phoneA, tokenA)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await RegisterAsync(phoneB, tokenB)).StatusCode);

        using var logout = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/logout");
        logout.Headers.Authorization = Bearer(phoneA);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.SendAsync(logout)).StatusCode);
        var sent = await SendTestAsync(await UserIdAsync(phoneA));

        Assert.Equal(1, sent.Accepted);
        var only = Assert.Single(_factory.Push.Sent);
        Assert.Equal(tokenB, only.Token);
    }

    [DatabaseFact]
    public async Task A_message_carries_its_link_and_phones_that_are_gone_are_turned_off()
    {
        var me = await SignInAsync(AuthApiFactory.RandomPhone(), "ProviderApp");
        var live = NewToken();
        var gone = NewToken();
        await RegisterAsync(me, live);
        await RegisterAsync(me, gone);
        _factory.Push.Gone.Add(gone);

        var sent = await SendTestAsync(await UserIdAsync(me), "workermarketplace://work/job/abc");

        Assert.Equal(1, sent.Accepted);
        Assert.Equal([gone], sent.Gone);
        var message = Assert.Single(_factory.Push.Sent);
        Assert.Equal("workermarketplace://work/job/abc", message.Data["url"]);
        var disabledAt = await _factory.WithDbValueAsync(db => db.Set<DeviceToken>().Where(d => d.Token == gone)
            .Select(d => d.DisabledAt).SingleAsync());
        Assert.NotNull(disabledAt);
    }

    private async Task<Application.Abstractions.PushResult> SendTestAsync(long userId, string? url = null)
    {
        using var scope = _factory.Services.CreateScope();
        var data = url is null ? new Dictionary<string, string>() : new Dictionary<string, string> { ["url"] = url };
        return await scope.ServiceProvider.GetRequiredService<DeviceTokenService>()
            .SendToUserAsync(userId, "Test", "Body", data, null, CancellationToken.None);
    }

    private static string NewToken() => $"ExponentPushToken[{Guid.NewGuid():N}]";

    private async Task<HttpResponseMessage> RegisterAsync(JsonElement tokens, string token, string platform = "android",
        string app = "CustomerApp")
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, "/api/v1/me/device-tokens")
        {
            Content = JsonContent.Create(new { token, platform, app }),
        };
        request.Headers.Authorization = Bearer(tokens);
        return await _client.SendAsync(request);
    }

    private async Task<HttpResponseMessage> DisableAsync(JsonElement tokens, string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/me/device-tokens/disable")
        {
            Content = JsonContent.Create(new { token }),
        };
        request.Headers.Authorization = Bearer(tokens);
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        return await _client.SendAsync(request);
    }

    private Task<long> UserIdAsync(JsonElement tokens) =>
        _factory.WithDbValueAsync(db => db.Set<User>()
            .Where(u => u.PhoneNumber == "+977" + tokens.GetProperty("phone").GetString())
            .Select(u => u.Id).SingleAsync());

    /// <summary>Signs in and returns the tokens with the phone number added (for finding the user row).</summary>
    private async Task<JsonElement> SignInAsync(string phone, string app)
    {
        var sent = await _client.PostAsJsonAsync("/api/v1/auth/send-otp", new { purpose = "Login", phone });
        Assert.Equal(HttpStatusCode.Accepted, sent.StatusCode);
        var response = await _client.PostAsJsonAsync("/api/v1/auth/verify-otp", new
        {
            purpose = "Login", phone, code = _factory.WhatsApp.LastCodeFor(phone), app,
            deviceName = "Test phone", platform = "android",
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var tokens = await Json(response);
        return JsonSerializer.SerializeToElement(new
        {
            accessToken = tokens.GetProperty("accessToken").GetString(),
            phone,
        });
    }

    private static AuthenticationHeaderValue Bearer(JsonElement tokens) =>
        new("Bearer", tokens.GetProperty("accessToken").GetString());

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
}
