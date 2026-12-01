using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity;

/// <summary>
/// Sends one-time codes (POST /auth/send-otp and staff step 1; FR-AUTH-001/002/003). Limits are counted from
/// idn.OtpRequests itself, so they survive restarts. The answer never reveals whether a number has an account.
/// </summary>
public sealed class OtpSender(
    IAppDbContext db, IClock clock, ISmsSender sms, Secrets secrets, IOptions<OtpOptions> options,
    ILogger<OtpSender> logger)
{
    public async Task<SendOtpResponse> SendLoginCodeAsync(SendOtpRequest request, string? ipAddress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!PhoneNumber.TryNormalise(request.Phone, out var phone))
        {
            throw Validation("phone", "PHONE_INVALID");
        }

        // Login only ever reaches customer/provider accounts (staff sign in by work email — FR-AUTH-016).
        var userId = await db.Set<User>()
            .Where(u => u.PhoneNumber == phone && !u.IsStaff)
            .Select(u => (long?)u.Id)
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);

        return await IssueAsync(phone, OtpPurpose.Login, userId, request.DeviceId, ipAddress, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>Staff "send the code again" with the step-1 challenge.</summary>
    public async Task<SendOtpResponse> ResendStaffCodeAsync(SendOtpRequest request, string? ipAddress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var userId = secrets.ReadChallenge(request.ChallengeId, clock.UtcNow.UtcDateTime)
                     ?? throw IdentityErrors.ChallengeInvalid();
        var phone = await db.Set<User>()
            .Where(u => u.Id == userId && u.IsStaff && u.Status == UserStatus.Active && u.PhoneNumber != null)
            .Select(u => u.PhoneNumber).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false)
            ?? throw IdentityErrors.ChallengeInvalid();

        return await IssueAsync(phone, OtpPurpose.StaffLogin, userId, request.DeviceId, ipAddress, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>Checks limits, cancels older codes, stores the hash of a new code and sends it by SMS.</summary>
    internal async Task<SendOtpResponse> IssueAsync(string phone, OtpPurpose purpose, long? userId, string? deviceId,
        string? ipAddress, CancellationToken cancellationToken)
    {
        var o = options.Value;
        var now = clock.UtcNow.UtcDateTime;
        var otps = db.Set<OtpRequest>();

        await CheckLimitsAsync(otps, phone, purpose, deviceId, ipAddress, now, o, cancellationToken).ConfigureAwait(false);

        // Only the newest code works: earlier unused codes for this phone + purpose stop working.
        await otps.Where(x => x.PhoneNumber == phone && x.Purpose == purpose
                              && x.ConsumedAtUtc == null && x.InvalidatedAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.InvalidatedAtUtc, now), cancellationToken)
            .ConfigureAwait(false);

        var code = Secrets.NewOtpCode();
        var row = new OtpRequest
        {
            PhoneNumber = phone,
            UserId = userId,
            Purpose = purpose,
            CodeHash = secrets.HashOtp(purpose, phone, code),
            ExpiresAtUtc = now.AddSeconds(o.ExpirySeconds),
            MaxAttempts = (byte)o.MaxAttempts,
            RequestIp = ipAddress is { Length: <= 45 } ? ipAddress : null,
            DeviceId = deviceId,
        };
        otps.Add(row);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            var minutes = o.ExpirySeconds / 60;
            await sms.SendAsync(phone,
                $"Your Worker Marketplace code is {code}. It expires in {minutes} minutes. Never share this code.",
                cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The code is never logged; only that sending failed.
            logger.LogError(ex, "SMS sending failed for OTP request {OtpRequestId}", row.Id);
            await otps.Where(x => x.Id == row.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.InvalidatedAtUtc, now), CancellationToken.None)
                .ConfigureAwait(false);
            throw IdentityErrors.SmsUnavailable();
        }

        return new SendOtpResponse(row.ExpiresAtUtc, now.AddSeconds(o.ResendCooldownSeconds), OtpOptions.CodeLength);
    }

    private static async Task CheckLimitsAsync(DbSet<OtpRequest> otps, string phone, OtpPurpose purpose,
        string? deviceId, string? ipAddress, DateTime now, OtpOptions o, CancellationToken ct)
    {
        // 1 per 60 s for the same phone + purpose.
        var latest = await otps.Where(x => x.PhoneNumber == phone && x.Purpose == purpose)
            .OrderByDescending(x => x.Id).Select(x => (DateTime?)x.CreatedAtUtc)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (latest is { } last && last > now.AddSeconds(-o.ResendCooldownSeconds))
        {
            throw IdentityErrors.TooManyRequests(last.AddSeconds(o.ResendCooldownSeconds) - now);
        }

        var hourAgo = now.AddHours(-1);
        await LimitAsync(otps.Where(x => x.PhoneNumber == phone && x.CreatedAtUtc > hourAgo), o.MaxPerPhonePerHour, now, ct)
            .ConfigureAwait(false);
        if (!string.IsNullOrEmpty(ipAddress))
        {
            await LimitAsync(otps.Where(x => x.RequestIp == ipAddress && x.CreatedAtUtc > hourAgo), o.MaxPerIpPerHour, now, ct)
                .ConfigureAwait(false);
        }

        if (!string.IsNullOrEmpty(deviceId))
        {
            await LimitAsync(otps.Where(x => x.DeviceId == deviceId && x.CreatedAtUtc > hourAgo), o.MaxPerDevicePerHour, now, ct)
                .ConfigureAwait(false);
        }
    }

    /// <summary>At most <paramref name="max"/> rows in the last hour; Retry-After = when the oldest counted one ages out.</summary>
    private static async Task LimitAsync(IQueryable<OtpRequest> lastHour, int max, DateTime now, CancellationToken ct)
    {
        var times = await lastHour.OrderByDescending(x => x.CreatedAtUtc).Select(x => x.CreatedAtUtc)
            .Take(max).ToListAsync(ct).ConfigureAwait(false);
        if (times.Count >= max)
        {
            throw IdentityErrors.TooManyRequests(times[^1].AddHours(1) - now);
        }
    }

    private static AppException Validation(string field, string code) =>
        new(ErrorKind.BusinessRule, ErrorCodes.ValidationFailed, "Please check the highlighted fields.",
            new Dictionary<string, string[]> { [field] = [code] });
}
