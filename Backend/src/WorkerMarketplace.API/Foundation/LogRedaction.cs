using System.Text.RegularExpressions;

namespace WorkerMarketplace.API.Foundation;

/// <summary>
/// Hides secrets that travel in URL paths before they reach the logs: staff password-link tokens, company invitation
/// tokens and signed file-link tokens.
/// </summary>
internal static partial class LogRedaction
{
    public static string Path(string path) => SecretSegment().Replace(path, "$1{token}");

    private const string SecretSegmentPattern =
        "(/auth/staff/password-links/|/company/invitations/|/files/content/)[^/?]+";

    [GeneratedRegex(SecretSegmentPattern, RegexOptions.IgnoreCase)]
    private static partial Regex SecretSegment();
}
