using System.Text.RegularExpressions;
using Serilog.Core;
using Serilog.Events;

namespace WorkerMarketplace.API.Foundation;

/// <summary>
/// Hides secrets that travel in URL paths before they reach the logs (API_AUTH_CATALOG_PROVIDERS §0.7):
/// staff password-link tokens, company invitation tokens and signed file-link tokens.
/// </summary>
internal static partial class LogRedaction
{
    public static string Path(string path) => SecretSegment().Replace(path, "$1{token}");

    [GeneratedRegex("(/auth/staff/password-links/|/company/invitations/|/files/content/)[^/?]+", RegexOptions.IgnoreCase)]
    private static partial Regex SecretSegment();
}

/// <summary>
/// Applies <see cref="LogRedaction"/> to the request path that ASP.NET Core attaches to every log entry
/// (the <c>RequestPath</c> property), so tokens in URLs never reach any log sink.
/// </summary>
internal sealed class RequestPathRedactionEnricher : ILogEventEnricher
{
    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        ArgumentNullException.ThrowIfNull(logEvent);
        if (logEvent.Properties.TryGetValue("RequestPath", out var value) && value is ScalarValue { Value: string path })
        {
            var redacted = LogRedaction.Path(path);
            if (!ReferenceEquals(redacted, path) && redacted != path)
            {
                logEvent.AddOrUpdateProperty(new LogEventProperty("RequestPath", new ScalarValue(redacted)));
            }
        }
    }
}
