using System.Diagnostics;
using Serilog.Context;

namespace WorkerMarketplace.API.Foundation;

/// <summary>
/// Gives every request a reference ID. Apps may send <c>X-Correlation-Id</c>; otherwise the W3C trace ID is used.
/// The ID is returned in the response header, attached to every log line, and shown as <c>traceId</c> in errors,
/// so support can find the log entry from the reference a user reads out (API_CONTRACT §4).
/// </summary>
internal sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Correlation-Id";
    private const int MaxLength = 64;
    private const string ItemKey = "WM.CorrelationId";

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = IsSafe(context.Request.Headers[HeaderName].ToString())
            ? context.Request.Headers[HeaderName].ToString()
            : Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier;

        context.Items[ItemKey] = correlationId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using (LogContext.PushProperty("CorrelationId", correlationId))
        {
            await next(context).ConfigureAwait(false);
        }
    }

    public static string GetTraceId(HttpContext context) =>
        context.Items.TryGetValue(ItemKey, out var value) && value is string id
            ? id
            : Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier;

    // Only short, plain IDs are accepted from callers, so the header can't be used to inject text into logs.
    private static bool IsSafe(string value) =>
        value.Length is > 0 and <= MaxLength
        && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.');
}
