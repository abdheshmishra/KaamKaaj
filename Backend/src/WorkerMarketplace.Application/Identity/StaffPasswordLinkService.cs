using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Identity.Contracts;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity;

/// <summary>
/// Staff set-up and reset links: checking a link and setting a password from it. Setting a password never signs
/// anyone in, and it ends all of the staff member's sessions.
/// </summary>
public sealed class StaffPasswordLinkService(
    IAppDbContext db,
    IClock clock,
    AuditTrail audit,
    IPasswordHasher<User> passwordHasher,
    IOptions<StaffOptions> staffOptions)
{
    public async Task<PasswordLinkInfo> CheckLinkAsync(string? token, CancellationToken cancellationToken)
    {
        var (link, user) = await FindUsableLinkAsync(token, cancellationToken).ConfigureAwait(false);
        return new PasswordLinkInfo(link.Purpose, MaskEmail(user.Email!), link.ExpiresAt,
            staffOptions.Value.PasswordMinLength);
    }

    /// <summary>Sets the password from a link. Never signs anyone in; ends all the staff member's sessions.</summary>
    public async Task SetPasswordAsync(SetStaffPasswordRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var now = clock.UtcNow.UtcDateTime;
        var (link, user) = await FindUsableLinkAsync(request.Token, cancellationToken).ConfigureAwait(false);

        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async ct =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(ct).ConfigureAwait(false);
            await UseLinksAsync(link, user.Id, now, ct).ConfigureAwait(false);

            user.PasswordHash = passwordHasher.HashPassword(user, request.NewPassword!);
            user.MustChangePassword = false;
            user.FailedLoginCount = 0;
            user.LockedUntil = null;
            var sessionsEnded = await EndAllSessionsAsync(user.Id, now, ct).ConfigureAwait(false);

            // The password itself is never written to the audit entry.
            audit.Add("staff.password-set", "User", user.PublicId.ToString(), user.Id, "Staff",
                new { linkPurpose = link.Purpose.ToString(), sessionsEnded });
            await db.SaveChangesAsync(ct).ConfigureAwait(false);

            await transaction.CommitIfStartedAsync(ct).ConfigureAwait(false);
        }, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>anita.k@ops.example.com → "an•••@ops.example.com".</summary>
    internal static string MaskEmail(string email)
    {
        var at = email.IndexOf('@', StringComparison.Ordinal);
        return at <= 0 ? "•••" : email[..Math.Min(2, at)] + "•••" + email[at..];
    }

    /// <summary>A link works only if it is the newest one for that person, unused and not expired.</summary>
    private async Task<(StaffPasswordLink Link, User User)> FindUsableLinkAsync(string? token, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 100)
        {
            throw IdentityErrors.LinkInvalid();
        }

        var now = clock.UtcNow.UtcDateTime;
        var hash = Secrets.HashToken(token);
        var links = db.Set<StaffPasswordLink>();
        var link = await links.AsNoTracking()
            .FirstOrDefaultAsync(l => l.TokenHash == hash, ct)
            .ConfigureAwait(false);
        if (link is null || link.UsedAt is not null || link.ExpiresAt <= now)
        {
            throw IdentityErrors.LinkInvalid();
        }

        var newestLinkId = await links
            .Where(l => l.UserId == link.UserId)
            .MaxAsync(l => l.Id, ct)
            .ConfigureAwait(false);
        var user = await db.Set<User>().FirstOrDefaultAsync(u => u.Id == link.UserId, ct).ConfigureAwait(false);
        if (newestLinkId != link.Id || user is null || !user.IsStaff || user.Status != UserStatus.Active
            || user.Email is null)
        {
            throw IdentityErrors.LinkInvalid();
        }

        return (link, user);
    }

    /// <summary>
    /// Uses up this link (single use, even if two requests arrive together) and any other open links.
    /// </summary>
    private async Task UseLinksAsync(StaffPasswordLink link, long userId, DateTime now, CancellationToken ct)
    {
        var links = db.Set<StaffPasswordLink>();
        var used = await links
            .Where(l => l.Id == link.Id && l.UsedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(l => l.UsedAt, now), ct)
            .ConfigureAwait(false);
        if (used == 0)
        {
            throw IdentityErrors.LinkInvalid();
        }

        await links
            .Where(l => l.UserId == userId && l.UsedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(l => l.UsedAt, now), ct)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Ends every open session of the user and their refresh tokens. Returns how many sessions ended.
    /// </summary>
    private async Task<int> EndAllSessionsAsync(long userId, DateTime now, CancellationToken ct)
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
                .SetProperty(s => s.RevokedReason, "PasswordReset"), ct)
            .ConfigureAwait(false);
        await db.Set<RefreshToken>()
            .Where(t => sessionIds.Contains(t.SessionId) && t.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(t => t.RevokedAt, now), ct)
            .ConfigureAwait(false);
        return sessionIds.Count;
    }
}
