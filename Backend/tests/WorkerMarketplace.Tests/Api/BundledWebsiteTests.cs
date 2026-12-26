using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace WorkerMarketplace.Tests.Api;

/// <summary>The customer website served by the API itself, for a host with room for one site (D-132). No database.</summary>
public sealed class BundledWebsiteTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "wm-test-site", Guid.NewGuid().ToString("N"));
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public BundledWebsiteTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "assets"));
        File.WriteAllText(Path.Combine(_root, "index.html"), "<div id=\"root\"></div>");
        File.WriteAllText(Path.Combine(_root, "assets", "app-1.js"), "1");
        Directory.CreateDirectory(Path.Combine(_root, "admin"));
        File.WriteAllText(Path.Combine(_root, "admin", "index.html"), "<div id=\"root\">admin</div>");
        File.WriteAllText(Path.Combine(_root, "app.apk"), "1");
        _factory = new TestApiFactory().WithWebHostBuilder(builder => builder.UseWebRoot(_root));
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/bookings/abc")]
    [InlineData("/healthy-homes")] // only /health itself belongs to the server
    public async Task Page_addresses_get_the_page_never_cached(string path)
    {
        var response = await _client.GetAsync(new Uri(path, UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("id=\"root\"", await response.Content.ReadAsStringAsync());
        Assert.True(response.Headers.CacheControl!.NoCache);
        Assert.True(response.Headers.Contains("Content-Security-Policy"));
    }

    [Theory]
    [InlineData("/admin", true)]
    [InlineData("/admin/", true)]
    [InlineData("/admin/password/abc", true)]
    [InlineData("/administrators", false)]
    public async Task The_admin_site_has_its_own_page(string path, bool admin)
    {
        var page = await _client.GetStringAsync(new Uri(path, UriKind.Relative));
        Assert.Equal(admin, page.Contains("admin", StringComparison.Ordinal));
    }

    [Fact]
    public async Task An_Android_app_can_be_downloaded()
    {
        var response = await _client.GetAsync(new Uri("/app.apk", UriKind.Relative));
        Assert.Equal("application/vnd.android.package-archive", response.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task Versioned_files_are_cached_for_long()
    {
        var response = await _client.GetAsync(new Uri("/assets/app-1.js", UriKind.Relative));
        Assert.Equal(TimeSpan.FromDays(365), response.Headers.CacheControl!.MaxAge);
    }

    [Theory]
    [InlineData("/api/v1/nothing")]
    [InlineData("/api")]
    [InlineData("/health/nothing")]
    [InlineData("/missing.js")]
    public async Task Unknown_server_addresses_and_files_stay_not_found(string path) =>
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(new Uri(path, UriKind.Relative))).StatusCode);
}
