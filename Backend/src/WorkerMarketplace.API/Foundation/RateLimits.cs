using System.Threading.RateLimiting;
using WorkerMarketplace.API.Identity;

namespace WorkerMarketplace.API.Foundation;

/// <summary>
/// Request limits. A limited caller gets 429 RATE_LIMITED.
/// </summary>
public static class RateLimits
{
    /// <summary>The invitation link preview: 30 looks per minute from one IP address.</summary>
    public const string InvitationPreview = "invitation-preview";

    /// <summary>Provider search, bookable times and a provider's free times: 60 requests per minute from one IP.</summary>
    public const string ProviderSearch = "provider-search";

    /// <summary>Booking requests: 10 per hour for one signed-in customer.</summary>
    public const string BookingRequests = "booking-requests";

    /// <summary>Checking or renewing a booking's arrival or completion code: 30 per hour for one user.</summary>
    public const string BookingCodeChecks = "booking-code-checks";

    private const int InvitationPreviewsPerMinute = 30;
    private const int BookingCodeChecksPerHour = 30;
    private const int BookingRequestsPerHour = 10;
    private const int SearchesPerMinute = 60;

    public static IServiceCollection AddApiRateLimits(this IServiceCollection services) =>
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(InvitationPreview, context => PerAddress(context, InvitationPreviewsPerMinute));
            options.AddPolicy(ProviderSearch, context => PerAddress(context, SearchesPerMinute));
            options.AddPolicy(BookingRequests, context => PerUserPerHour(context, BookingRequestsPerHour));
            options.AddPolicy(BookingCodeChecks, context => PerUserPerHour(context, BookingCodeChecksPerHour));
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

    /// <summary>Counted per signed-in user (the token's subject), falling back to the IP address.</summary>
    private static RateLimitPartition<string> PerUserPerHour(HttpContext context, int perHour) =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.User.FindFirst(AuthClaims.Subject)?.Value
            ?? context.Connection.RemoteIpAddress?.ToString()
            ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = perHour,
                Window = TimeSpan.FromHours(1),
                QueueLimit = 0,
            });
}
