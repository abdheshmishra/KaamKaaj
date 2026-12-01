using System.Threading.RateLimiting;

namespace WorkerMarketplace.API.Foundation;

/// <summary>
/// Request limits for pages anyone can open without signing in. A limited caller gets 429 RATE_LIMITED.
/// </summary>
public static class RateLimits
{
    /// <summary>The invitation link preview: 30 looks per minute from one IP address.</summary>
    public const string InvitationPreview = "invitation-preview";

    private const int InvitationPreviewsPerMinute = 30;

    public static IServiceCollection AddApiRateLimits(this IServiceCollection services) =>
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(InvitationPreview, context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = InvitationPreviewsPerMinute,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                }));
        });
}
