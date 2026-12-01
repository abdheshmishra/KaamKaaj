using System.Security.Claims;
using WorkerMarketplace.Application.Abstractions;

namespace WorkerMarketplace.API.Identity;

/// <summary>The signed-in user for the current request (null when anonymous).</summary>
internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public long? UserId =>
        long.TryParse(accessor.HttpContext?.User.FindFirstValue(AuthClaims.InternalUserId), out var id) ? id : null;

    public string? Role => accessor.HttpContext?.User.FindFirstValue(AuthClaims.Role);
}
