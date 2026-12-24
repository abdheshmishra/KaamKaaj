using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using WorkerMarketplace.API.Files;
using WorkerMarketplace.API.Identity.Access;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Files;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.API.Identity;

/// <summary>Bearer-token sign-in for every API request, and the access rules that run after it.</summary>
internal static class AuthenticationSetup
{
    public static IServiceCollection AddApiAuthentication(this IServiceCollection services)
    {
        services.AddMemoryCache();
        services.AddHttpContextAccessor();
        services.AddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>();
        services.AddScoped<ICurrentUser, HttpCurrentUser>();
        services.AddScoped<IRequestContext, HttpRequestContext>();
        services.AddScoped<IPublicBaseUrl, HttpPublicBaseUrl>();
        services.AddSingleton<LegalTexts>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        // Configured from the final settings (so test and environment overrides apply), not at registration time.
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<AuthOptions>>((jwt, auth) => ConfigureJwt(jwt, auth.Value));

        services.AddSingleton<IUserAccessCache, UserAccessCache>();
        services.AddSingleton<IUserAccessNotifier, UserAccessNotifier>();
        services.AddAuthorization(AccessPolicyProvider.AddNamedPolicies);
        services.AddSingleton<IAuthorizationPolicyProvider, AccessPolicyProvider>();
        services.AddScoped<IAuthorizationHandler, AccessHandler>();
        services.AddSingleton<IAuthorizationMiddlewareResultHandler, AccessDeniedWriter>();
        return services;
    }

    private static void ConfigureJwt(JwtBearerOptions jwt, AuthOptions settings)
    {
        jwt.MapInboundClaims = false;
        jwt.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = settings.Issuer,
            ValidAudience = settings.Audience,
            IssuerSigningKey = JwtAccessTokenIssuer.SigningKey(settings),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = AuthClaims.Subject,
            RoleClaimType = AuthClaims.Role,
        };
        jwt.Events = new JwtBearerEvents
        {
            OnMessageReceived = ReadHubTokenFromQuery,
            OnTokenValidated = AttachUserAsync,
            OnChallenge = WriteUnauthenticatedAsync,
        };
    }

    /// <summary>
    /// The live-update hub gets the token in the query string (browsers can't send headers with WebSockets). Only for
    /// the hub path; everywhere else the token must be in the Authorization header.
    /// </summary>
    private static Task ReadHubTokenFromQuery(MessageReceivedContext context)
    {
        var token = context.Request.Query["access_token"];
        if (!string.IsNullOrEmpty(token)
            && context.HttpContext.Request.Path.StartsWithSegments(Realtime.RealtimeSetup.HubPath, StringComparison.Ordinal))
        {
            context.Token = token;
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Looks up the user behind the token (cached for up to 60 seconds) and adds server-side facts used by the access
    /// rules: internal Id, account status, roles still held and current staff permissions.
    /// </summary>
    private static async Task AttachUserAsync(TokenValidatedContext context)
    {
        if (!Guid.TryParse(context.Principal?.FindFirstValue(AuthClaims.Subject), out var publicId))
        {
            context.Fail("Token has no valid subject.");
            return;
        }

        var http = context.HttpContext;
        var cache = http.RequestServices.GetRequiredService<IUserAccessCache>();
        var access = await cache.GetAsync(publicId, http.RequestServices, http.RequestAborted).ConfigureAwait(false);
        if (access is null || access.Status is UserStatus.Deactivated or UserStatus.Anonymised)
        {
            context.Fail("Account not usable.");
            return;
        }

        var identity = (ClaimsIdentity)context.Principal!.Identity!;
        identity.AddClaim(new Claim(AuthClaims.InternalUserId, access.Id.ToString(CultureInfo.InvariantCulture)));
        identity.AddClaim(new Claim(AccessClaims.Status, access.Status.ToString()));
        identity.AddClaim(new Claim(AccessClaims.IsStaff, access.IsStaff ? "true" : "false"));
        identity.AddClaims(access.Roles.Select(role => new Claim(AccessClaims.HeldRole, role.ToString())));
        identity.AddClaims(access.Permissions.Select(code => new Claim(AccessClaims.CurrentPermission, code)));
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
        var problemContext = new ProblemDetailsContext { HttpContext = context.HttpContext, ProblemDetails = problem };
        await writer.WriteAsync(problemContext).ConfigureAwait(false);
    }
}
