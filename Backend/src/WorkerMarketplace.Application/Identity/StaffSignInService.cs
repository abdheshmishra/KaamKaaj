using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Identity.Contracts;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity;

/// <summary>
/// Staff sign-in step 1: work email and password, then a code is texted to the staff member's phone.
/// Step 2 (the code) is checked by <see cref="SignInService"/>. Every attempt is written to the audit log.
/// </summary>
public sealed class StaffSignInService(
    IAppDbContext db,
    IClock clock,
    Secrets secrets,
    OtpSender otpSender,
    AuditTrail audit,
    IPasswordHasher<User> passwordHasher,
    IOptions<StaffOptions> staffOptions)
{
    private const string PasswordCheckAction = "auth.staff-password-check";

    // Used when the email is unknown, so a wrong email takes as long as a wrong password (no timing hint).
    private static readonly string DummyHash =
        new PasswordHasher<User>().HashPassword(new User(), "not-a-real-password-0000");

    public async Task<StaffChallengeResponse> CheckPasswordAsync(StaffLoginRequest request, string? ipAddress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var now = clock.UtcNow.UtcDateTime;
        var email = request.Email!.Trim();
        var password = request.Password!;

        var user = await db.Set<User>()
            .FirstOrDefaultAsync(u => u.Email == email && u.IsStaff, cancellationToken)
            .ConfigureAwait(false);
        if (user is null)
        {
            passwordHasher.VerifyHashedPassword(new User(), DummyHash, password);
            await audit.RecordNowAsync(PasswordCheckAction, "User", "unknown", null, "Anonymous",
                new { result = "Failure" }, cancellationToken).ConfigureAwait(false);
            throw IdentityErrors.WrongEmailOrPassword();
        }

        var entityId = user.PublicId.ToString();
        if (user.LockedUntil is { } lockedUntil && lockedUntil > now)
        {
            await audit.RecordNowAsync(PasswordCheckAction, "User", entityId, user.Id, "Staff",
                new { result = "Locked" }, cancellationToken).ConfigureAwait(false);
            throw IdentityErrors.AccountLocked(lockedUntil - now);
        }

        var passwordOk = IsPasswordCorrect(user, password);
        // Same generic answer for: wrong password, no password yet / reset pending, closed account, no phone.
        var canSignIn = passwordOk
                        && !user.MustChangePassword
                        && user.Status == UserStatus.Active
                        && user.PhoneNumber is not null;
        if (!canSignIn)
        {
            var result = CountFailedAttempt(user, passwordOk, now);
            audit.Add(PasswordCheckAction, "User", entityId, user.Id, "Staff", new { result });
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            throw IdentityErrors.WrongEmailOrPassword();
        }

        user.FailedLoginCount = 0;
        user.LockedUntil = null;
        audit.Add(PasswordCheckAction, "User", entityId, user.Id, "Staff", new { result = "Success" });
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return await SendSignInCodeAsync(user, ipAddress, now, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>+9779812345612 → "+977 98XX-XXX-X12".</summary>
    internal static string MaskPhone(string e164) =>
        e164.Length == 14 ? $"+977 {e164[4..6]}XX-XXX-X{e164[^2..]}" : "+977 XXXX-XXX-XXX";

    private bool IsPasswordCorrect(User user, string password)
    {
        var verified = user.PasswordHash is not null
                       && passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password)
                           is PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded;
        if (!verified)
        {
            // Spend the same time as a real check, so a missing password gives no timing hint.
            passwordHasher.VerifyHashedPassword(user, DummyHash, password);
        }

        return verified;
    }

    /// <summary>
    /// Counts a wrong password on an active account and locks the account after too many in a row.
    /// Returns the result to write to the audit log.
    /// </summary>
    private string CountFailedAttempt(User user, bool passwordOk, DateTime now)
    {
        if (passwordOk || user.Status != UserStatus.Active)
        {
            return "Failure";
        }

        var options = staffOptions.Value;
        user.FailedLoginCount++;
        if (user.FailedLoginCount < options.LockoutFailures)
        {
            return "Failure";
        }

        user.LockedUntil = now.AddMinutes(options.LockoutMinutes);
        user.FailedLoginCount = 0;
        return "Lockout";
    }

    /// <summary>Texts the code and returns the signed challenge that step 2 must send back.</summary>
    private async Task<StaffChallengeResponse> SendSignInCodeAsync(User user, string? ipAddress, DateTime now,
        CancellationToken ct)
    {
        var phone = user.PhoneNumber!;
        var sent = await otpSender.IssueAsync(phone, OtpPurpose.StaffLogin, user.Id, null, ipAddress, ct)
            .ConfigureAwait(false);
        var challengeExpires = now.AddMinutes(staffOptions.Value.ChallengeMinutes);
        var expires = sent.ExpiresAtUtc < challengeExpires ? sent.ExpiresAtUtc : challengeExpires;
        var challengeId = secrets.NewChallenge(user.Id, challengeExpires);
        return new StaffChallengeResponse(challengeId, MaskPhone(phone), expires, sent.ResendAvailableAtUtc);
    }
}
