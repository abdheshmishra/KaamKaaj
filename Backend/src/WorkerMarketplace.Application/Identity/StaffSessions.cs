using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity;

/// <summary>Ends a staff member's sessions (password set, reset, deactivated).</summary>
internal static class StaffSessions
{
    /// <summary>Ends every open session of the user and their refresh tokens. Returns how many sessions ended.</summary>
    public static async Task<int> EndAllAsync(IAppDbContext db, long userId, DateTime now, string reason,
        CancellationToken ct)
    {
        var sessions = db.Set<UserSession>();
        var sessionIds = await sessions
            .Where(s => s.UserId == userId && s.RevokedAt == null)
            .Select(s => s.Id)
            .ToListAsync(ct)
            .ConfigureAwait(false);
        await sessions
            .Where(s => sessionIds.Contains(s.Id))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(s => s.RevokedAt, now)
                .SetProperty(s => s.RevokedReason, reason), ct)
            .ConfigureAwait(false);
        await db.Set<RefreshToken>()
            .Where(t => sessionIds.Contains(t.SessionId) && t.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(t => t.RevokedAt, now), ct)
            .ConfigureAwait(false);
        return sessionIds.Count;
    }
}
