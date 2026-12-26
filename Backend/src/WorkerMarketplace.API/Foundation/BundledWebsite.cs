using Microsoft.Net.Http.Headers;

namespace WorkerMarketplace.API.Foundation;

/// <summary>
/// Serves the customer website from <c>wwwroot</c> when the package has it (D-132), for a host with room for one site
/// only. The rules are those of DEPLOYMENT_GUIDE section 6. Without <c>wwwroot/index.html</c> this does nothing.
/// </summary>
internal static class BundledWebsite
{
    private const string ContentPolicy = "default-src 'self'; connect-src 'self'; style-src 'self' 'unsafe-inline'; "
        + "img-src 'self' data: blob: https://tile.openstreetmap.org; frame-ancestors 'none'; object-src 'none'; base-uri 'self'";

    public static WebApplication UseBundledWebsite(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        if (!app.Environment.WebRootFileProvider.GetFileInfo("index.html").Exists)
        {
            return app;
        }

        var files = new StaticFileOptions
        {
            OnPrepareResponse = context =>
            {
                // Files in /assets have their version in the name; the page itself must always be the newest.
                var isAsset = context.Context.Request.Path.StartsWithSegments("/assets", StringComparison.Ordinal);
                context.Context.Response.Headers[HeaderNames.CacheControl] =
                    isAsset ? "public, max-age=31536000, immutable" : "no-cache";
                context.Context.Response.Headers[HeaderNames.ContentSecurityPolicy] = ContentPolicy;
            },
        };
        app.UseStaticFiles(files);

        // The site's own page addresses (/bookings/…) → the page; unknown API addresses and files stay 404.
        app.MapFallbackToFile("/", "index.html", files).AllowAnonymous();
        app.MapFallbackToFile("{*path:nonfile:regex(^(?!(api|hubs|health)(/|$)).*$)}", "index.html", files).AllowAnonymous();
        return app;
    }
}
