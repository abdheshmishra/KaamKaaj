using System.Collections.Concurrent;
using System.Globalization;
using Serilog.Core;
using Serilog.Events;

namespace WorkerMarketplace.Tests.Identity;

/// <summary>Keeps every log line (message plus property values), so tests can check what was logged.</summary>
public sealed class CapturingLogSink : ILogEventSink
{
    private readonly ConcurrentQueue<string> _lines = new();

    public IEnumerable<string> Lines => _lines;

    public void Emit(LogEvent logEvent)
    {
        ArgumentNullException.ThrowIfNull(logEvent);
        var message = logEvent.RenderMessage(CultureInfo.InvariantCulture);
        var propertyValues = string.Join(" ", logEvent.Properties.Select(p => p.Value.ToString()));
        _lines.Enqueue(message + " " + propertyValues);
    }
}
