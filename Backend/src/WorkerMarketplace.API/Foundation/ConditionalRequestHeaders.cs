namespace WorkerMarketplace.API.Foundation;

/// <summary>Reading If-Match / If-None-Match and writing ETag headers for "edit only if unchanged" requests.</summary>
internal static class ConditionalRequestHeaders
{
    /// <summary>The header's value, or null when it is missing or empty.</summary>
    public static string? HeaderOrNull(this HttpRequest request, string name) =>
        request.Headers[name].ToString() is { Length: > 0 } value ? value : null;

    public static string? IfMatch(this HttpRequest request) => request.HeaderOrNull("If-Match");

    /// <summary>Sends the ETag in quotes, as HTTP requires.</summary>
    public static void SetETag(this HttpResponse response, string etag) => response.Headers.ETag = "\"" + etag + "\"";
}
