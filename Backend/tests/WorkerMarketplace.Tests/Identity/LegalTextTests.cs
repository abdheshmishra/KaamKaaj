using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WorkerMarketplace.API.Identity;
using WorkerMarketplace.Tests.Api;

namespace WorkerMarketplace.Tests.Identity;

/// <summary>
/// GET /api/v1/legal/{document} (D-130): the text of the version people accept, from the Legal folder, Nepali with an
/// English fallback, nothing until the owner's text is in. No database needed.
/// </summary>
public sealed class LegalTextTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "wm-legal-" + Guid.NewGuid().ToString("N"));
    private readonly TestApiFactory _base = new();
    private readonly WebApplicationFactory<Program> _factory;

    public LegalTextTests()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "terms-2027.1.en.md"), "# Terms of service\n\nBe kind.\n");
        File.WriteAllText(Path.Combine(_folder, "terms-2027.1.ne.md"), "# सेवाका सर्तहरू\n\nदयालु बन्नुहोस्।\n");
        File.WriteAllText(Path.Combine(_folder, "privacy-2027.1.en.md"), "We keep little.");
        File.WriteAllText(Path.Combine(_folder, "terms-2026.9.en.md"), "An old version.");
        _factory = _base.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Legal:Folder"] = _folder,
                ["Terms:TermsVersion"] = "2027.1",
                ["Terms:PrivacyVersion"] = "2027.1",
                ["Terms:ProviderAgreementVersion"] = "2027.1",
            })));
    }

    public void Dispose()
    {
        _factory.Dispose();
        _base.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task The_current_version_is_served_in_the_asked_language()
    {
        var english = await GetAsync("terms", "en");
        var nepali = await GetAsync("terms", "ne-NP");

        Assert.Equal("2027.1", english.GetProperty("version").GetString());
        Assert.Equal("en", english.GetProperty("language").GetString());
        Assert.Equal("# Terms of service\n\nBe kind.", english.GetProperty("text").GetString());
        Assert.Equal("ne", nepali.GetProperty("language").GetString());
        Assert.StartsWith("# सेवाका सर्तहरू", nepali.GetProperty("text").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Nepali_falls_back_to_English_and_a_missing_text_is_null()
    {
        var privacy = await GetAsync("privacy", "ne");
        var agreement = await GetAsync("provider-agreement", "en");

        Assert.Equal("en", privacy.GetProperty("language").GetString());
        Assert.Equal("We keep little.", privacy.GetProperty("text").GetString());
        Assert.Equal("2027.1", agreement.GetProperty("version").GetString());
        Assert.Equal(JsonValueKind.Null, agreement.GetProperty("text").ValueKind);
        var missing = _factory.Services.GetRequiredService<LegalTexts>().Missing();
        Assert.Equal(["provider-agreement"], missing);
    }

    [Fact]
    public async Task Unknown_documents_are_not_found_and_odd_versions_never_reach_the_disk()
    {
        using var client = _factory.CreateClient();
        var unknown = await client.GetAsync(new Uri("/api/v1/legal/cookies", UriKind.Relative));
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);

        using var odd = _base.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Legal:Folder"] = _folder,
                ["Terms:TermsVersion"] = "../terms-2027.1",
            })));
        using var oddClient = odd.CreateClient();
        var text = JsonDocument.Parse(await oddClient.GetStringAsync(new Uri("/api/v1/legal/terms", UriKind.Relative)))
            .RootElement;
        Assert.Equal(JsonValueKind.Null, text.GetProperty("text").ValueKind);
    }

    private async Task<JsonElement> GetAsync(string document, string language)
    {
        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/legal/{document}");
        request.Headers.AcceptLanguage.ParseAdd(language);
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
    }
}
