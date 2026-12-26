using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Net.Http.Headers;

namespace WorkerMarketplace.API.Foundation;

/// <summary>
/// Serves the customer website from <c>wwwroot</c> when the package has it (D-132), and the admin website from
/// <c>wwwroot/admin</c> (D-133), for a host with room for one site only. The Android apps can be downloaded too. The rules are those of DEPLOYMENT_GUIDE section 6. Without <c>wwwroot/index.html</c> this does nothing.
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

        var types = new FileExtensionContentTypeProvider();
        types.Mappings[".apk"] = "application/vnd.android.package-archive";
        var files = new StaticFileOptions
        {
            ContentTypeProvider = types,
            OnPrepareResponse = context =>
            {
                // Files in /assets have their version in the name; the page itself must always be the newest.
                var path = context.Context.Request.Path;
                var isAsset = path.StartsWithSegments("/assets", StringComparison.Ordinal)
                    || path.StartsWithSegments("/admin/assets", StringComparison.Ordinal);
                context.Context.Response.Headers[HeaderNames.CacheControl] =
                    isAsset ? "public, max-age=31536000, immutable" : "no-cache";
                context.Context.Response.Headers[HeaderNames.ContentSecurityPolicy] = ContentPolicy;
            },
        };
        app.UseStaticFiles(files);

        // The site's own page addresses (/bookings/…) → the page; unknown API addresses and files stay 404.
        app.MapFallbackToFile("/", "index.html", files).AllowAnonymous();
        app.MapFallbackToFile("{*path:nonfile:regex(^(?!(api|hubs|health)(/|$)).*$)}", "index.html", files).AllowAnonymous();
        if (app.Environment.WebRootFileProvider.GetFileInfo("admin/index.html").Exists)
        {
            app.MapFallbackToFile("/admin/{*path:nonfile}", "admin/index.html", files).AllowAnonymous();
        }

        return app;
    }
}
