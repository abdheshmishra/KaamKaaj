using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity;

/// <summary>Gives and takes away a user's roles. Roles are never deleted: a taken-away role keeps its row.</summary>
internal static class UserRoleWriter
{
    /// <summary>Gives the user the role, or gives it back if it was taken away earlier.</summary>
    public static async Task GrantRoleAsync(this IAppDbContext db, long userId, RoleId role, DateTime now,
        CancellationToken ct)
    {
        var existing = await db.Set<UserRole>()
            .FirstOrDefaultAsync(r => r.UserId == userId && r.RoleId == role, ct).ConfigureAwait(false);
        if (existing is null)
        {
            db.Set<UserRole>().Add(new UserRole { UserId = userId, RoleId = role, GrantedAt = now });
            return;
        }

        if (existing.RevokedAt is not null)
        {
            existing.RevokedAt = null;
            existing.GrantedAt = now;
        }
    }

    /// <summary>
    /// Takes the role away and signs out every session that is using it, so access ends at once
    /// (the session's refresh tokens stop working too).
    /// </summary>
    public static async Task RevokeRoleAsync(this IAppDbContext db, long userId, RoleId role, string reason,
        DateTime now, CancellationToken ct)
    {
        var existing = await db.Set<UserRole>()
            .FirstOrDefaultAsync(r => r.UserId == userId && r.RoleId == role && r.RevokedAt == null, ct)
            .ConfigureAwait(false);
        if (existing is not null)
        {
            existing.RevokedAt = now;
        }

        var sessions = await db.Set<UserSession>()
            .Where(s => s.UserId == userId && s.ActiveRoleId == role && s.RevokedAt == null)
            .ToListAsync(ct).ConfigureAwait(false);
        foreach (var session in sessions)
        {
            session.RevokedAt = now;
            session.RevokedReason = reason;
        }

        var sessionIds = sessions.Select(s => s.Id).ToList();
        var tokens = await db.Set<RefreshToken>()
            .Where(t => sessionIds.Contains(t.SessionId) && t.RevokedAt == null)
            .ToListAsync(ct).ConfigureAwait(false);
        foreach (var token in tokens)
        {
            token.RevokedAt = now;
        }
    }
}
