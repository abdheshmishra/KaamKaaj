using System.Text.Json;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace WorkerMarketplace.API.Foundation;

/// <summary>
/// Small JSON body for health endpoints: overall status plus each check's status. Error details are never
/// included (they go to the logs).
/// </summary>
internal static class HealthResponseWriter
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static Task WriteAsync(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json; charset=utf-8";
        context.Response.Headers.CacheControl = "no-store";
        var body = new
        {
            status = report.Status.ToString(),
            checks = report.Entries.ToDictionary(e => e.Key, e => e.Value.Status.ToString()),
        };
        return context.Response.WriteAsync(JsonSerializer.Serialize(body, Json));
    }
}
