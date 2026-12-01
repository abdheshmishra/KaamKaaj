using System.Threading.RateLimiting;

namespace WorkerMarketplace.API.Foundation;

/// <summary>
/// Request limits for pages anyone can open without signing in. A limited caller gets 429 RATE_LIMITED.
/// </summary>
public static class RateLimits
{
    /// <summary>The invitation link preview: 30 looks per minute from one IP address.</summary>
    public const string InvitationPreview = "invitation-preview";

    /// <summary>Provider search, bookable times and a provider's free times: 60 requests per minute from one IP.</summary>
    public const string ProviderSearch = "provider-search";

    private const int InvitationPreviewsPerMinute = 30;
    private const int SearchesPerMinute = 60;

    public static IServiceCollection AddApiRateLimits(this IServiceCollection services) =>
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(InvitationPreview, context => PerAddress(context, InvitationPreviewsPerMinute));
            options.AddPolicy(ProviderSearch, context => PerAddress(context, SearchesPerMinute));
        });

    private static RateLimitPartition<string> PerAddress(HttpContext context, int perMinute) =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = perMinute,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            });
}
