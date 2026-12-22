using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Infrastructure.Push;

namespace WorkerMarketplace.Tests.Unit;

/// <summary>The Expo push sender against a fake Expo service (no network).</summary>
public sealed class ExpoPushSenderTests
{
    [Fact]
    public async Task Sends_each_phone_a_message_and_reports_phones_that_are_gone()
    {
        var handler = new FakeExpo("""
            {"data":[{"status":"ok","id":"t1"},
                     {"status":"error","message":"not registered","details":{"error":"DeviceNotRegistered"}}]}
            """);
        using var http = new HttpClient(handler);
        var sender = new ExpoPushSender(http, Options.Create(new PushOptions { ExpoAccessToken = "secret" }),
            NullLogger<ExpoPushSender>.Instance);

        var result = await sender.SendAsync(["ExponentPushToken[a]", "ExponentPushToken[b]"], "Hello", "Body",
            new Dictionary<string, string> { ["url"] = "workermarketplace://booking/1" }, CancellationToken.None);

        Assert.Equal(1, result.Accepted);
        Assert.Equal(["ExponentPushToken[b]"], result.Gone);
        Assert.Empty(result.Errors);
        Assert.Equal("Bearer secret", handler.Authorization);
        using var body = JsonDocument.Parse(handler.Body!);
        var first = body.RootElement[0];
        Assert.Equal("ExponentPushToken[a]", first.GetProperty("to").GetString());
        Assert.Equal("Hello", first.GetProperty("title").GetString());
        Assert.Equal("workermarketplace://booking/1", first.GetProperty("data").GetProperty("url").GetString());
        Assert.Equal(2, body.RootElement.GetArrayLength());
    }

    [Fact]
    public async Task A_refused_request_is_reported_not_thrown()
    {
        using var http = new HttpClient(new FakeExpo("{}", HttpStatusCode.TooManyRequests));
        var sender = new ExpoPushSender(http, Options.Create(new PushOptions()), NullLogger<ExpoPushSender>.Instance);

        var result = await sender.SendAsync(["ExponentPushToken[a]"], "Hi", "Body",
            new Dictionary<string, string>(), CancellationToken.None);

        Assert.Equal(0, result.Accepted);
        Assert.Equal(["HTTP 429"], result.Errors);
    }

    private sealed class FakeExpo(string reply, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        public string? Body { get; private set; }

        public string? Authorization { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            Authorization = request.Headers.Authorization?.ToString();
            return new HttpResponseMessage(status) { Content = new StringContent(reply, Encoding.UTF8, "application/json") };
        }
    }
}
