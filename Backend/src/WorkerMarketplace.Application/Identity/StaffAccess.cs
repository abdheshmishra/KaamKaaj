using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity;

/// <summary>
/// Staff step 1 (work email + password), set-up / reset links and setting a password (FR-AUTH-008/014, T-02).
/// Step 2 is the SMS code, checked by <see cref="SignInService"/>. Every attempt is written to the audit log.
/// </summary>
public sealed class StaffAccess(
    IAppDbContext db, IClock clock, Secrets secrets, OtpSender otpSender, AuditTrail audit,
    IPasswordHasher<User> passwordHasher, IOptions<StaffOptions> staffOptions)
{
    // Used when the email is unknown, so a wrong email takes as long as a wrong password (no timing hint).
    private static readonly string DummyHash = new PasswordHasher<User>().HashPassword(new User(), "not-a-real-password-0000");

    public async Task<StaffChallengeResponse> CheckPasswordAsync(StaffLoginRequest request, string? ipAddress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var o = staffOptions.Value;
        var now = clock.UtcNow.UtcDateTime;
        var email = request.Email!.Trim();
        var users = db.Set<User>();

        var user = await users.FirstOrDefaultAsync(u => u.Email == email && u.IsStaff, cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            passwordHasher.VerifyHashedPassword(new User(), DummyHash, request.Password!);
            await audit.RecordNowAsync("auth.staff-password-check", "User", "unknown", null, "Anonymous",
                new { result = "Failure" }, cancellationToken).ConfigureAwait(false);
            throw IdentityErrors.WrongEmailOrPassword();
        }

        var entityId = user.PublicId.ToString();
        if (user.LockedUntilUtc is { } lockedUntil && lockedUntil > now)
        {
            await audit.RecordNowAsync("auth.staff-password-check", "User", entityId, user.Id, "Staff",
                new { result = "Locked" }, cancellationToken).ConfigureAwait(false);
            throw IdentityErrors.AccountLocked(lockedUntil - now);
        }

        var passwordOk = user.PasswordHash is not null
                         && passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password!)
                             is PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded;
        if (!passwordOk)
        {
            passwordHasher.VerifyHashedPassword(user, DummyHash, request.Password!);
        }

        // Same generic answer for: wrong password, no password yet / reset pending, closed account, no phone.
        var usable = passwordOk && !user.MustChangePassword && user.Status == UserStatus.Active && user.PhoneNumber is not null;
        if (!usable)
        {
            string result;
            if (!passwordOk && user.Status == UserStatus.Active)
            {
                user.FailedLoginCount++;
                if (user.FailedLoginCount >= o.LockoutFailures)
                {
                    user.LockedUntilUtc = now.AddMinutes(o.LockoutMinutes);
                    user.FailedLoginCount = 0;
                    result = "Lockout";
                }
                else
                {
                    result = "Failure";
                }
            }
            else
            {
                result = "Failure";
            }

            audit.Add("auth.staff-password-check", "User", entityId, user.Id, "Staff", new { result });
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            throw IdentityErrors.WrongEmailOrPassword();
        }

        user.FailedLoginCount = 0;
        user.LockedUntilUtc = null;
        audit.Add("auth.staff-password-check", "User", entityId, user.Id, "Staff", new { result = "Success" });
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var sent = await otpSender.IssueAsync(user.PhoneNumber!, OtpPurpose.StaffLogin, user.Id, null, ipAddress,
            cancellationToken).ConfigureAwait(false);
        var challengeExpires = now.AddMinutes(o.ChallengeMinutes);
        return new StaffChallengeResponse(secrets.NewChallenge(user.Id, challengeExpires), MaskPhone(user.PhoneNumber!),
            sent.ExpiresAtUtc < challengeExpires ? sent.ExpiresAtUtc : challengeExpires, sent.ResendAvailableAtUtc);
    }

    public async Task<PasswordLinkInfo> CheckLinkAsync(string? token, CancellationToken cancellationToken)
    {
        var (link, user) = await FindUsableLinkAsync(token, cancellationToken).ConfigureAwait(false);
        return new PasswordLinkInfo(link.Purpose, MaskEmail(user.Email!), link.ExpiresAtUtc, staffOptions.Value.PasswordMinLength);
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
            await using var transaction = db.Database.CurrentTransaction is null
                ? await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false)
                : null;

            // Single use, even if two requests arrive together.
            var used = await db.Set<StaffPasswordLink>()
                .Where(l => l.Id == link.Id && l.UsedAtUtc == null)
                .ExecuteUpdateAsync(s => s.SetProperty(l => l.UsedAtUtc, now), ct).ConfigureAwait(false);
            if (used == 0)
            {
                throw IdentityErrors.LinkInvalid();
            }

            await db.Set<StaffPasswordLink>()
                .Where(l => l.UserId == user.Id && l.UsedAtUtc == null)
                .ExecuteUpdateAsync(s => s.SetProperty(l => l.UsedAtUtc, now), ct).ConfigureAwait(false);

            user.PasswordHash = passwordHasher.HashPassword(user, request.NewPassword!);
            user.MustChangePassword = false;
            user.FailedLoginCount = 0;
            user.LockedUntilUtc = null;

            var sessionIds = await db.Set<UserSession>()
                .Where(s => s.UserId == user.Id && s.RevokedAtUtc == null).Select(s => s.Id).ToListAsync(ct).ConfigureAwait(false);
            await db.Set<UserSession>().Where(s => sessionIds.Contains(s.Id))
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAtUtc, now).SetProperty(x => x.RevokedReason, "PasswordReset"), ct)
                .ConfigureAwait(false);
            await db.Set<RefreshToken>().Where(t => sessionIds.Contains(t.SessionId) && t.RevokedAtUtc == null)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAtUtc, now), ct).ConfigureAwait(false);

            // The password itself is never written to the audit entry.
            audit.Add("staff.password-set", "User", user.PublicId.ToString(), user.Id, "Staff",
                new { linkPurpose = link.Purpose.ToString(), sessionsEnded = sessionIds.Count });
            await db.SaveChangesAsync(ct).ConfigureAwait(false);

            if (transaction is not null)
            {
                await transaction.CommitAsync(ct).ConfigureAwait(false);
            }
        }, cancellationToken).ConfigureAwait(false);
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
        var link = await db.Set<StaffPasswordLink>().AsNoTracking().FirstOrDefaultAsync(l => l.TokenHash == hash, ct)
            .ConfigureAwait(false);
        if (link is null || link.UsedAtUtc is not null || link.ExpiresAtUtc <= now)
        {
            throw IdentityErrors.LinkInvalid();
        }

        var newest = await db.Set<StaffPasswordLink>().Where(l => l.UserId == link.UserId)
            .MaxAsync(l => l.Id, ct).ConfigureAwait(false);
        var user = await db.Set<User>().FirstOrDefaultAsync(u => u.Id == link.UserId, ct).ConfigureAwait(false);
        if (newest != link.Id || user is null || !user.IsStaff || user.Status != UserStatus.Active || user.Email is null)
        {
            throw IdentityErrors.LinkInvalid();
        }

        return (link, user);
    }

    /// <summary>+9779812345612 → "+977 98XX-XXX-X12".</summary>
    internal static string MaskPhone(string e164) =>
        e164.Length == 14 ? $"+977 {e164[4..6]}XX-XXX-X{e164[^2..]}" : "+977 XXXX-XXX-XXX";

    /// <summary>anita.k@ops.example.com → "an•••@ops.example.com".</summary>
    internal static string MaskEmail(string email)
    {
        var at = email.IndexOf('@', StringComparison.Ordinal);
        return at <= 0 ? "•••" : email[..Math.Min(2, at)] + "•••" + email[at..];
    }
}
