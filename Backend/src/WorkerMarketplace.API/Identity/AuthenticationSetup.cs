using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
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
        services.AddScoped<WorkerMarketplace.Application.Files.IPublicBaseUrl, WorkerMarketplace.API.Files.HttpPublicBaseUrl>();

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

        services.AddSingleton<IUserAccessCache, UserAccessCache>();
        services.AddSingleton<IUserAccessNotifier, UserAccessNotifier>();
        services.AddAuthorization(AccessPolicyProvider.AddNamedPolicies);
        services.AddSingleton<IAuthorizationPolicyProvider, AccessPolicyProvider>();
        services.AddScoped<IAuthorizationHandler, AccessHandler>();
        services.AddSingleton<IAuthorizationMiddlewareResultHandler, AccessDeniedWriter>();
        return services;
    }

    /// <summary>
    /// Looks up the user behind the token (cached ≤ 60 s, API_CONTRACT §2) and adds server-side facts used by the access
    /// rules: internal Id, account status, roles still held and current staff permissions.
    /// </summary>
    private static async Task AttachUserAsync(TokenValidatedContext context)
    {
        if (!Guid.TryParse(context.Principal?.FindFirstValue(AuthClaims.Subject), out var publicId))
        {
            context.Fail("Token has no valid subject.");
            return;
        }

        var access = await context.HttpContext.RequestServices.GetRequiredService<IUserAccessCache>()
            .GetAsync(publicId, context.HttpContext.RequestServices, context.HttpContext.RequestAborted).ConfigureAwait(false);
        if (access is null || access.Status is UserStatus.Deactivated or UserStatus.Anonymised)
        {
            context.Fail("Account not usable.");
            return;
        }

        var identity = (ClaimsIdentity)context.Principal!.Identity!;
        identity.AddClaim(new Claim(AuthClaims.InternalUserId, access.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        identity.AddClaim(new Claim(AccessClaims.Status, access.Status.ToString()));
        identity.AddClaim(new Claim(AccessClaims.IsStaff, access.IsStaff ? "true" : "false"));
        identity.AddClaims(access.Roles.Select(r => new Claim(AccessClaims.HeldRole, r.ToString())));
        identity.AddClaims(access.Permissions.Select(p => new Claim(AccessClaims.CurrentPermission, p)));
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
}

/// <summary>The signed-in user for the current request (null when anonymous).</summary>
internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public long? UserId =>
        long.TryParse(accessor.HttpContext?.User.FindFirstValue(AuthClaims.InternalUserId), out var id) ? id : null;

    public string? Role => accessor.HttpContext?.User.FindFirstValue(AuthClaims.Role);
}

/// <summary>IP address and reference ID of the current request, for audit entries.</summary>
internal sealed class HttpRequestContext(IHttpContextAccessor accessor) : IRequestContext
{
    public string? IpAddress => accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    public string? CorrelationId =>
        accessor.HttpContext is { } context ? WorkerMarketplace.API.Foundation.CorrelationIdMiddleware.GetTraceId(context) : null;
}

/// <summary>What the access rules need to know about a user, as currently stored.</summary>
public sealed record UserAccess(long Id, UserStatus Status, bool IsStaff, IReadOnlyList<RoleId> Roles, IReadOnlyList<string> Permissions);

/// <summary>
/// Short-lived (60 s) cache of <see cref="UserAccess"/>. Code that changes a user's status, roles or permissions calls
/// <see cref="Forget"/> so the change applies on the very next request.
/// </summary>
public interface IUserAccessCache
{
    Task<UserAccess?> GetAsync(Guid userPublicId, IServiceProvider services, CancellationToken cancellationToken);

    void Forget(Guid userPublicId);
}

internal sealed class UserAccessCache(IMemoryCache cache) : IUserAccessCache
{
    private static readonly TimeSpan CacheTime = TimeSpan.FromSeconds(60);

    public Task<UserAccess?> GetAsync(Guid userPublicId, IServiceProvider services, CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync(Key(userPublicId), async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheTime;
            var db = services.GetRequiredService<AppDbContext>();
            var user = await db.Set<User>().AsNoTracking().Where(u => u.PublicId == userPublicId)
                .Select(u => new { u.Id, u.Status, u.IsStaff }).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
            if (user is null)
            {
                return null;
            }

            var roles = await db.Set<UserRole>().AsNoTracking().Where(r => r.UserId == user.Id && r.RevokedAtUtc == null)
                .Select(r => r.RoleId).ToListAsync(cancellationToken).ConfigureAwait(false);
            var permissions = user.IsStaff
                ? await (from sp in db.Set<StaffPermission>()
                         join p in db.Set<Permission>() on sp.PermissionId equals p.Id
                         where sp.UserId == user.Id && sp.RevokedAtUtc == null
                         select p.Code).ToListAsync(cancellationToken).ConfigureAwait(false)
                : [];
            return new UserAccess(user.Id, user.Status, user.IsStaff, roles, permissions);
        });

    public void Forget(Guid userPublicId) => cache.Remove(Key(userPublicId));

    private static string Key(Guid id) => $"user-access:{id}";
}

/// <summary>Forgets the cached access facts of a user whose roles/status/permissions changed.</summary>
internal sealed class UserAccessNotifier(IUserAccessCache cache) : IUserAccessNotifier
{
    public void Changed(Guid userPublicId) => cache.Forget(userPublicId);
}
