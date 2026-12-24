using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace WorkerMarketplace.Tests.Api;

/// <summary>
/// Behind a reverse proxy the API must see the real caller (D-126): the proxy's X-Forwarded-For / -Proto are
/// believed only when the connection comes from a proxy named in Network:KnownProxies; anyone else's are ignored.
/// </summary>
public sealed class ProxyHeaderTests(TestApiFactory factory) : IClassFixture<TestApiFactory>
{
    private const string TrustedProxy = "10.20.30.40";

    [Theory]
    [InlineData(TrustedProxy, "203.0.113.7", "https")] // the named proxy: its word is taken
    [InlineData("198.51.100.9", "198.51.100.9", "http")] // anyone else: their header is ignored
    public async Task Forwarded_headers_are_believed_only_from_a_known_proxy(string connectionFrom, string expectedIp,
        string expectedScheme)
    {
        using var app = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Network:KnownProxies:0", TrustedProxy);
            builder.ConfigureServices(services => services.AddSingleton<IStartupFilter>(new ConnectionFrom(connectionFrom)));
        });
        using var client = app.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/test-only/caller");
        request.Headers.Add("X-Forwarded-For", "203.0.113.7");
        request.Headers.Add("X-Forwarded-Proto", "https");

        var answer = await client.SendAsync(request);
        var body = await answer.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.Equal(expectedIp, body.GetProperty("ip").GetString());
        Assert.Equal(expectedScheme, body.GetProperty("scheme").GetString());
    }

    /// <summary>Makes the test connection look as if it came from this address (the test server has none).</summary>
    private sealed class ConnectionFrom(string address) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                context.Connection.RemoteIpAddress = IPAddress.Parse(address);
                return nextMiddleware(context);
            });
            next(app);
        };
    }
}
