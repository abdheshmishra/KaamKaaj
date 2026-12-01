using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Infrastructure.Persistence;

namespace WorkerMarketplace.API.Identity;

/// <summary>Bearer-token sign-in for every API request (API_CONTRACT §2).</summary>
internal static class AuthenticationSetup
{
    private static readonly TimeSpan UserCacheTime = TimeSpan.FromSeconds(60);

    public static IServiceCollection AddApiAuthentication(this IServiceCollection services)
    {
        services.AddMemoryCache();
        services.AddHttpContextAccessor();
        services.AddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>();
        services.AddScoped<ICurrentUser, HttpCurrentUser>();
        services.AddScoped<IRequestContext, HttpRequestContext>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        // Configured from the final settings (so test and environment overrides apply), not at registration time.
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<AuthOptions>>((jwt, auth) =>
            {
                var o = auth.Value;
                jwt.MapInboundClaims = false;
                jwt.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = o.Issuer,
                    ValidAudience = o.Audience,
                    IssuerSigningKey = JwtAccessTokenIssuer.SigningKey(o),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = AuthClaims.Subject,
                    RoleClaimType = AuthClaims.Role,
                };
                jwt.Events = new JwtBearerEvents
                {
                    OnTokenValidated = AttachUserAsync,
                    OnChallenge = WriteUnauthenticatedAsync,
                };
            });

        services.AddAuthorization();
        return services;
    }

    /// <summary>Looks up the user behind the token (cached 60 s) and adds the internal Id for audit columns.</summary>
    private static async Task AttachUserAsync(TokenValidatedContext context)
    {
        if (!Guid.TryParse(context.Principal?.FindFirstValue(AuthClaims.Subject), out var publicId))
        {
            context.Fail("Token has no valid subject.");
            return;
        }

        var cache = context.HttpContext.RequestServices.GetRequiredService<IMemoryCache>();
        var user = await cache.GetOrCreateAsync($"auth-user:{publicId}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = UserCacheTime;
            var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
            return await db.Set<User>().AsNoTracking().Where(u => u.PublicId == publicId)
                .Select(u => new CachedUser(u.Id, u.Status)).FirstOrDefaultAsync(context.HttpContext.RequestAborted)
                .ConfigureAwait(false);
        }).ConfigureAwait(false);

        if (user is null || user.Status is UserStatus.Deactivated or UserStatus.Anonymised)
        {
            context.Fail("Account not usable.");
            return;
        }

        var identity = (ClaimsIdentity)context.Principal!.Identity!;
        identity.AddClaim(new Claim(AuthClaims.InternalUserId, user.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)));
    }

    /// <summary>401 as Problem Details: TOKEN_EXPIRED for an expired token, otherwise UNAUTHENTICATED.</summary>
    private static async Task WriteUnauthenticatedAsync(JwtBearerChallengeContext context)
    {
        context.HandleResponse();
        var expired = context.AuthenticateFailure is SecurityTokenExpiredException;
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status401Unauthorized,
            Title = expired ? "Your sign-in has expired." : "Please sign in.",
        };
        problem.Extensions["code"] = expired ? ErrorCodes.TokenExpired : ErrorCodes.Unauthenticated;
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        var writer = context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
        await writer.WriteAsync(new ProblemDetailsContext { HttpContext = context.HttpContext, ProblemDetails = problem })
            .ConfigureAwait(false);
    }

    private sealed record CachedUser(long Id, UserStatus Status);
}

/// <summary>The signed-in user for the current request (null when anonymous).</summary>
internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public long? UserId =>
        long.TryParse(accessor.HttpContext?.User.FindFirstValue(AuthClaims.InternalUserId), out var id) ? id : null;
}

/// <summary>IP address and reference ID of the current request, for audit entries.</summary>
internal sealed class HttpRequestContext(IHttpContextAccessor accessor) : IRequestContext
{
    public string? IpAddress => accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    public string? CorrelationId =>
        accessor.HttpContext is { } context ? WorkerMarketplace.API.Foundation.CorrelationIdMiddleware.GetTraceId(context) : null;
}
