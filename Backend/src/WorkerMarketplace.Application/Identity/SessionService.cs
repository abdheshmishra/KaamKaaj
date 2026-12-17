using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Identity.Contracts;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity;

/// <summary>
/// Keeps signed-in sessions going: refresh, switching the active role, listing devices and signing out.
/// Refresh tokens rotate on every use; reusing an old one ends the whole session, except within a short grace period
/// right after it was replaced (D-074). Staff sessions keep their original end time, however often they refresh.
/// </summary>
public sealed class SessionService(
    IAppDbContext db,
    IClock clock,
    SessionTokenFactory sessionTokens,
    IProviderAccess providers,
    IOptions<AuthOptions> authOptions,
    ILogger<SessionService> logger)
{
    /// <summary>POST /auth/refresh: swaps a refresh token for new tokens.</summary>
    public async Task<AuthResult> RefreshAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            throw IdentityErrors.SignInRequired();
        }

        var now = clock.UtcNow.UtcDateTime;
        var current = await FindRefreshTokenAsync(refreshToken, now, cancellationToken).ConfigureAwait(false);
        var session = await db.Set<UserSession>()
            .FirstAsync(s => s.Id == current.SessionId, cancellationToken)
            .ConfigureAwait(false);
        var user = await db.Set<User>().AsNoTracking()
            .FirstAsync(u => u.Id == current.UserId, cancellationToken)
            .ConfigureAwait(false);
        if (!CanRefresh(current, session, user, now))
        {
            throw IdentityErrors.SignInRequired();
        }

        // Customers and providers get a fresh period from now; staff keep the session's original end time.
        var expires = user.IsStaff ? current.ExpiresAt : now.AddDays(authOptions.Value.RefreshTokenDays);
        // Permissions are read again, so a change applies at the next refresh.
        var permissions = user.IsStaff
            ? await db.StaffPermissionCodesAsync(user.Id, cancellationToken).ConfigureAwait(false)
            : [];

        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async ct =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(ct).ConfigureAwait(false);

            // Only one request can use a refresh token. Another request with it inside the grace period (two tabs, a
            // reply that never arrived) gets new tokens too; outside it the request is refused.
            var used = await db.Set<RefreshToken>()
                .Where(t => t.Id == current.Id && t.UsedAt == null && t.RevokedAt == null)
                .ExecuteUpdateAsync(setters => setters.SetProperty(t => t.UsedAt, now), ct)
                .ConfigureAwait(false);
            if (used == 0 && !await InGracePeriodAsync(current.Id, now, ct).ConfigureAwait(false))
            {
                throw IdentityErrors.SignInRequired();
            }

            session.LastSeenAt = now;
            var (newToken, newRow) = await ReplaceRefreshTokenAsync(session, current, expires, ct)
                .ConfigureAwait(false);

            await transaction.CommitIfStartedAsync(ct).ConfigureAwait(false);

            var bundle = sessionTokens.CreateBundle(user, session, session.ActiveRoleId, permissions, newToken, newRow);
            return new AuthResult(bundle, newToken, session.App);
        }, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Signs out one session: the session and all its refresh tokens stop working; push to that device stops.
    /// </summary>
    public async Task LogoutAsync(Guid sessionPublicId, long userId, string reason, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow.UtcDateTime;
        var session = await db.Set<UserSession>()
            .FirstOrDefaultAsync(s => s.PublicId == sessionPublicId && s.UserId == userId, cancellationToken)
            .ConfigureAwait(false);
        if (session is null || session.RevokedAt is not null)
        {
            return; // already signed out: nothing to do
        }

        session.RevokedAt = now;
        session.RevokedReason = reason;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await db.Set<RefreshToken>()
            .Where(t => t.SessionId == session.Id && t.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(t => t.RevokedAt, now), cancellationToken)
            .ConfigureAwait(false);
        await db.Set<DeviceToken>()
            .Where(d => d.SessionId == session.Id && d.DisabledAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(d => d.DisabledAt, now), cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// PUT /auth/me/active-role: same session, new tokens, and the refresh token rotated in the same family.
    /// The role must be held, usable and allowed in this app (moving between the customer and provider apps is a
    /// hand-off, not a switch).
    /// </summary>
    public async Task<AuthResult> SwitchActiveRoleAsync(long userId, Guid sessionPublicId, RoleId role,
        CancellationToken cancellationToken)
    {
        var now = clock.UtcNow.UtcDateTime;
        var session = await db.Set<UserSession>()
            .FirstOrDefaultAsync(s => s.PublicId == sessionPublicId && s.UserId == userId && s.RevokedAt == null,
                cancellationToken)
            .ConfigureAwait(false) ?? throw IdentityErrors.SignInRequired();
        var user = await db.Set<User>().AsNoTracking()
            .FirstAsync(u => u.Id == userId, cancellationToken)
            .ConfigureAwait(false);
        if (!await CanSwitchToAsync(userId, session.App, role, cancellationToken).ConfigureAwait(false))
        {
            throw new AppException(ErrorKind.Forbidden, ErrorCodes.Forbidden, "This role is no longer available.");
        }

        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async ct =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(ct).ConfigureAwait(false);
            var current = await FindSessionRefreshTokenAsync(session.Id, now, ct).ConfigureAwait(false)
                          ?? throw IdentityErrors.SignInRequired();
            var used = await db.Set<RefreshToken>()
                .Where(t => t.Id == current.Id && t.UsedAt == null)
                .ExecuteUpdateAsync(setters => setters.SetProperty(t => t.UsedAt, now), ct)
                .ConfigureAwait(false);
            if (used == 0)
            {
                throw IdentityErrors.SignInRequired();
            }

            session.ActiveRoleId = role;
            session.LastSeenAt = now;
            var expires = now.AddDays(authOptions.Value.RefreshTokenDays);
            var (newToken, newRow) = await ReplaceRefreshTokenAsync(session, current, expires, ct)
                .ConfigureAwait(false);

            await transaction.CommitIfStartedAsync(ct).ConfigureAwait(false);

            var bundle = sessionTokens.CreateBundle(user, session, role, [], newToken, newRow) with
            {
                ActiveRole = role,
            };
            return new AuthResult(bundle, newToken, session.App);
        }, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>GET /auth/sessions: my sessions that are still signed in.</summary>
    public async Task<SessionList> ListSessionsAsync(long userId, Guid currentSessionPublicId,
        CancellationToken cancellationToken)
    {
        var sessions = await db.Set<UserSession>().AsNoTracking()
            .Where(s => s.UserId == userId && s.RevokedAt == null)
            .OrderByDescending(s => s.LastSeenAt)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var items = sessions
            .Select(s => new SessionItem(s.PublicId, s.App, s.DeviceName, s.Platform, s.ActiveRoleId, s.CreatedAt,
                s.LastSeenAt, IsCurrent: s.PublicId == currentSessionPublicId))
            .ToList();
        return new SessionList(items);
    }

    /// <summary>POST /auth/sessions/{id}/revoke: sign out one of my devices. Another user's session → 404.</summary>
    public async Task RevokeSessionAsync(long userId, Guid sessionPublicId, CancellationToken cancellationToken)
    {
        var exists = await db.Set<UserSession>()
            .AnyAsync(s => s.PublicId == sessionPublicId && s.UserId == userId, cancellationToken)
            .ConfigureAwait(false);
        if (!exists)
        {
            throw AppException.NotFound();
        }

        await LogoutAsync(sessionPublicId, userId, "UserRevoked", cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// The refresh token row for this token. A token that was already used ends its whole session first, because it
    /// may have been stolen, unless it was replaced only moments ago (grace period, D-074).
    /// </summary>
    private async Task<RefreshToken> FindRefreshTokenAsync(string refreshToken, DateTime now, CancellationToken ct)
    {
        var hash = Secrets.HashToken(refreshToken);
        var current = await db.Set<RefreshToken>().AsNoTracking()
            .FirstOrDefaultAsync(t => t.TokenHash == hash, ct)
            .ConfigureAwait(false) ?? throw IdentityErrors.SignInRequired();
        if (current.UsedAt is { } usedAt && !WithinGrace(usedAt, now))
        {
            await EndFamilyAfterReuseAsync(current, now).ConfigureAwait(false);
            throw IdentityErrors.SignInRequired();
        }

        return current;
    }

    /// <summary>Whether the token was used only moments ago (another request won the race with it).</summary>
    private async Task<bool> InGracePeriodAsync(long tokenId, DateTime now, CancellationToken ct)
    {
        var token = await db.Set<RefreshToken>().AsNoTracking()
            .Where(t => t.Id == tokenId)
            .Select(t => new { t.UsedAt, t.RevokedAt })
            .FirstAsync(ct)
            .ConfigureAwait(false);
        return token.RevokedAt is null && token.UsedAt is { } usedAt && WithinGrace(usedAt, now);
    }

    private bool WithinGrace(DateTime usedAt, DateTime now) =>
        now - usedAt <= TimeSpan.FromSeconds(authOptions.Value.RefreshReuseGraceSeconds);

    private static bool CanRefresh(RefreshToken token, UserSession session, User user, DateTime now) =>
        token.RevokedAt is null
        && token.ExpiresAt > now
        && session.RevokedAt is null
        && user.Status is not (UserStatus.Deactivated or UserStatus.Anonymised);

    /// <summary>The newest refresh token of the session that is still usable, or null.</summary>
    private Task<RefreshToken?> FindSessionRefreshTokenAsync(long sessionId, DateTime now, CancellationToken ct) =>
        db.Set<RefreshToken>().AsNoTracking()
            .Where(t => t.SessionId == sessionId && t.UsedAt == null && t.RevokedAt == null && t.ExpiresAt > now)
            .OrderByDescending(t => t.Id)
            .FirstOrDefaultAsync(ct);

    /// <summary>Stores a new refresh token in the same family and links the used one to it.</summary>
    private async Task<(string Token, RefreshToken Row)> ReplaceRefreshTokenAsync(UserSession session,
        RefreshToken current, DateTime expires, CancellationToken ct)
    {
        var refreshTokens = db.Set<RefreshToken>();
        var (newToken, newRow) = SessionTokenFactory.NewRefreshToken(session, current.FamilyId, expires);
        refreshTokens.Add(newRow);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        await refreshTokens
            .Where(t => t.Id == current.Id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(t => t.ReplacedByTokenId, newRow.Id), ct)
            .ConfigureAwait(false);
        return (newToken, newRow);
    }

    /// <summary>Whether the role may be switched to in this app and the user can still use it.</summary>
    private async Task<bool> CanSwitchToAsync(long userId, ClientApp app, RoleId role, CancellationToken ct)
    {
        var allowedInApp = app switch
        {
            ClientApp.CustomerApp => role == RoleId.Customer,
            ClientApp.ProviderApp => AccountRules.ProviderRoles.Contains(role),
            ClientApp.CustomerWeb or ClientApp.ProviderWeb =>
                role == RoleId.Customer || AccountRules.ProviderRoles.Contains(role),
            _ => false, // staff sessions don't switch roles
        };
        if (!allowedInApp)
        {
            return false;
        }

        var roles = await db.ActiveRolesAsync(userId, ct).ConfigureAwait(false);
        if (!roles.Contains(role) || AccountRules.StaffRoles.Contains(role))
        {
            return false;
        }

        return role != RoleId.CompanyMember
               || await providers.HasActiveMembershipAsync(userId, ct).ConfigureAwait(false);
    }

    /// <summary>Reuse of an already-rotated token means it may have been stolen: end the whole session.</summary>
    private async Task EndFamilyAfterReuseAsync(RefreshToken reused, DateTime now)
    {
        logger.LogWarning("Refresh token reuse detected; session {SessionId} ended", reused.SessionId);
        await db.Set<RefreshToken>()
            .Where(t => t.FamilyId == reused.FamilyId && t.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(t => t.RevokedAt, now), CancellationToken.None)
            .ConfigureAwait(false);
        await db.Set<UserSession>()
            .Where(s => s.Id == reused.SessionId && s.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(s => s.RevokedAt, now)
                .SetProperty(s => s.RevokedReason, "TokenReuse"), CancellationToken.None)
            .ConfigureAwait(false);
    }
}
