namespace WorkerMarketplace.API.Foundation;

/// <summary>
/// Which language to answer in: <c>Accept-Language: ne</c> → Nepali with English fallback,
/// anything else → English. (A signed-in user's saved preference is added with the profile endpoints.)
/// </summary>
internal static class RequestLanguage
{
    public static string Of(HttpContext context)
    {
        var header = context.Request.Headers.AcceptLanguage.ToString();
        var first = header
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault() ?? "";
        return first.StartsWith("ne", StringComparison.OrdinalIgnoreCase) ? "ne" : "en";
    }
}
