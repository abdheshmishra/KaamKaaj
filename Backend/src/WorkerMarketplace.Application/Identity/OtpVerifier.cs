using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity;

/// <summary>
/// Checks one-time codes: only the newest code for a phone and purpose counts, wrong attempts are counted, and a code
/// can be used only once.
/// </summary>
public sealed class OtpVerifier(IAppDbContext db, Secrets secrets)
{
    /// <summary>The newest code sent to this phone for this purpose (optionally for one user), or null.</summary>
    public Task<OtpRequest?> FindLatestAsync(string phone, OtpPurpose purpose, long? userId, CancellationToken ct) =>
        db.Set<OtpRequest>().AsNoTracking()
            .Where(otp => otp.PhoneNumber == phone
                          && otp.Purpose == purpose
                          && (userId == null || otp.UserId == userId))
            .OrderByDescending(otp => otp.Id)
            .FirstOrDefaultAsync(ct);

    /// <summary>
    /// Returns the code row when the code is right. Expired, used or cancelled → OTP_EXPIRED; wrong → the attempt is
    /// counted and the code stops working after the allowed number of attempts.
    /// </summary>
    public async Task<OtpRequest> CheckAsync(OtpRequest? otp, OtpPurpose purpose, string phone, string code,
        DateTime now, CancellationToken ct)
    {
        if (otp is null)
        {
            throw IdentityErrors.NoMatchingCode();
        }

        if (otp.ConsumedAt is not null || otp.InvalidatedAt is not null || otp.ExpiresAt <= now)
        {
            throw IdentityErrors.CodeExpired();
        }

        if (!secrets.OtpMatches(otp.CodeHash, purpose, phone, code))
        {
            throw await RecordWrongAttemptAsync(otp, now, ct).ConfigureAwait(false);
        }

        return otp;
    }

    /// <summary>Marks the code as used. Only one request can do this, even if two arrive together.</summary>
    public async Task ConsumeAsync(OtpRequest otp, DateTime now, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(otp);

        var consumed = await db.Set<OtpRequest>()
            .Where(row => row.Id == otp.Id
                          && row.ConsumedAt == null
                          && row.InvalidatedAt == null
                          && row.ExpiresAt > now)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.ConsumedAt, now), ct)
            .ConfigureAwait(false);
        if (consumed == 0)
        {
            throw IdentityErrors.CodeExpired();
        }
    }

    /// <summary>
    /// Counts a wrong attempt and returns the error to throw (the last allowed attempt cancels the code).
    /// </summary>
    private async Task<AppException> RecordWrongAttemptAsync(OtpRequest otp, DateTime now, CancellationToken ct)
    {
        var otps = db.Set<OtpRequest>();
        await otps
            .Where(row => row.Id == otp.Id && row.ConsumedAt == null && row.InvalidatedAt == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(row => row.AttemptCount, row => (byte)(row.AttemptCount + 1)), ct)
            .ConfigureAwait(false);

        var attempts = otp.AttemptCount + 1;
        if (attempts < otp.MaxAttempts)
        {
            return IdentityErrors.WrongCode(otp.MaxAttempts - attempts);
        }

        await otps
            .Where(row => row.Id == otp.Id && row.InvalidatedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.InvalidatedAt, now), ct)
            .ConfigureAwait(false);
        return IdentityErrors.TooManyAttempts();
    }
}
