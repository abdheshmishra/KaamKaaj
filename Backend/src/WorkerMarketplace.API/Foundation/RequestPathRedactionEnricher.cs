using Serilog.Core;
using Serilog.Events;

namespace WorkerMarketplace.API.Foundation;

/// <summary>
/// Applies <see cref="LogRedaction"/> to the request path that ASP.NET Core attaches to every log entry
/// (the <c>RequestPath</c> property), so tokens in URLs never reach any log sink.
/// </summary>
internal sealed class RequestPathRedactionEnricher : ILogEventEnricher
{
    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        ArgumentNullException.ThrowIfNull(logEvent);
        if (!logEvent.Properties.TryGetValue("RequestPath", out var value)
            || value is not ScalarValue { Value: string path })
        {
            return;
        }

        var redacted = LogRedaction.Path(path);
        if (!ReferenceEquals(redacted, path) && redacted != path)
        {
            logEvent.AddOrUpdateProperty(new LogEventProperty("RequestPath", new ScalarValue(redacted)));
        }
    }
}
