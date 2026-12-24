using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Identity;

namespace WorkerMarketplace.API.Identity;

/// <summary>One legal document as the websites and apps show it. <c>Text</c> is null until the owner's text is in.</summary>
public sealed record LegalTextView(string Document, string Version, string Language, string? Text);

/// <summary>
/// The owner's legal texts (D-130, KI-013): plain text files in the API's <c>Legal</c> folder named
/// <c>{document}-{version}.{language}.md</c>, e.g. <c>terms-2027.1.en.md</c>. The version is the one people must accept
/// (setting <c>Terms</c>), so the text shown is always the text being accepted. Nepali falls back to English.
/// </summary>
public sealed partial class LegalTexts(IWebHostEnvironment environment, IConfiguration configuration,
    IOptions<TermsOptions> terms)
{
    public const string Terms = "terms";
    public const string Privacy = "privacy";
    public const string ProviderAgreement = "provider-agreement";

    public static readonly IReadOnlyList<string> Documents = [Terms, Privacy, ProviderAgreement];

    /// <summary>Folder of the text files: setting <c>Legal:Folder</c>, else <c>Legal</c>; relative to the API's folder.</summary>
    public string Folder => Path.Combine(environment.ContentRootPath, configuration["Legal:Folder"] is { Length: > 0 } folder ? folder : "Legal");

    public string? VersionOf(string document) => document switch
    {
        Terms => terms.Value.TermsVersion,
        Privacy => terms.Value.PrivacyVersion,
        ProviderAgreement => terms.Value.ProviderAgreementVersion,
        _ => null,
    };

    /// <summary>Null for an unknown document.</summary>
    public async Task<LegalTextView?> FindAsync(string document, string language, CancellationToken ct)
    {
        var version = VersionOf(document);
        if (version is null)
        {
            return null;
        }

        foreach (var tryLanguage in language == "ne" ? new[] { "ne", "en" } : ["en"])
        {
            var path = PathOf(document, version, tryLanguage);
            if (path is not null && File.Exists(path))
            {
                var text = await File.ReadAllTextAsync(path, ct).ConfigureAwait(false);
                return new LegalTextView(document, version, tryLanguage, text.Trim());
            }
        }

        return new LegalTextView(document, version, language, null);
    }

    /// <summary>Documents whose current version has no English text yet (start-up warning).</summary>
    public IReadOnlyList<string> Missing() =>
        [.. Documents.Where(d => PathOf(d, VersionOf(d)!, "en") is not { } path || !File.Exists(path))];

    /// <summary>Null when the version holds characters that don't belong in a file name.</summary>
    private string? PathOf(string document, string version, string language) =>
        SafeVersion().IsMatch(version) ? Path.Combine(Folder, $"{document}-{version}.{language}.md") : null;

    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9._-]{0,19}$")]
    private static partial Regex SafeVersion();
}
