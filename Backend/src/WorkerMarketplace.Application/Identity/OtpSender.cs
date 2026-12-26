using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Identity.Contracts;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity;

/// <summary>
/// Sends one-time codes (POST /auth/send-otp and staff sign-in step 1). Limits are counted from the stored code
/// requests themselves, so they survive restarts. The answer never reveals whether a number has an account.
/// </summary>
public sealed class OtpSender(
    IAppDbContext db,
    IClock clock,
    ISmsSender sms,
    IWhatsAppSender whatsApp,
    Secrets secrets,
    IOptions<OtpOptions> options,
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

        // Login only ever reaches customer/provider accounts (staff sign in by work email).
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
            .Select(u => u.PhoneNumber)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false) ?? throw IdentityErrors.ChallengeInvalid();

        return await IssueAsync(phone, OtpPurpose.StaffLogin, userId, request.DeviceId, ipAddress, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>Checks limits, cancels older codes, stores the hash of a new code and sends it (<c>Otp:Channel</c>).</summary>
    internal async Task<SendOtpResponse> IssueAsync(string phone, OtpPurpose purpose, long? userId, string? deviceId,
        string? ipAddress, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var now = clock.UtcNow.UtcDateTime;
        var otps = db.Set<OtpRequest>();

        await CheckLimitsAsync(otps, phone, purpose, deviceId, ipAddress, now, settings, cancellationToken)
            .ConfigureAwait(false);

        // Only the newest code works: earlier unused codes for this phone + purpose stop working.
        await otps
            .Where(x => x.PhoneNumber == phone
                        && x.Purpose == purpose
                        && x.ConsumedAt == null
                        && x.InvalidatedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.InvalidatedAt, now), cancellationToken)
            .ConfigureAwait(false);

        var code = settings.TestCode is { Length: > 0 } testCode ? testCode : Secrets.NewOtpCode();
        var row = new OtpRequest
        {
            PhoneNumber = phone,
            UserId = userId,
            Purpose = purpose,
            CodeHash = secrets.HashOtp(purpose, phone, code),
            ExpiresAt = now.AddSeconds(settings.ExpirySeconds),
            MaxAttempts = (byte)settings.MaxAttempts,
            RequestIp = ipAddress is { Length: <= 45 } ? ipAddress : null,
            DeviceId = deviceId,
        };
        otps.Add(row);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            var minutes = settings.ExpirySeconds / 60;
            if (settings.Channel == OtpOptions.WhatsAppChannel)
            {
                await whatsApp.SendCodeAsync(phone, code, minutes, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                await sms.SendAsync(phone,
                    $"Your Worker Marketplace code is {code}. It expires in {minutes} minutes. Never share this code.",
                    cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The code is never logged; only that sending failed.
            logger.LogError(ex, "Sending the code by {Channel} failed for OTP request {OtpRequestId}", settings.Channel, row.Id);
            await otps
                .Where(x => x.Id == row.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.InvalidatedAt, now), CancellationToken.None)
                .ConfigureAwait(false);
            throw IdentityErrors.SmsUnavailable();
        }

        var resendAt = now.AddSeconds(settings.ResendCooldownSeconds);
        return new SendOtpResponse(row.ExpiresAt, resendAt, OtpOptions.CodeLength);
    }

    private static async Task CheckLimitsAsync(DbSet<OtpRequest> otps, string phone, OtpPurpose purpose,
        string? deviceId, string? ipAddress, DateTime now, OtpOptions settings, CancellationToken ct)
    {
        // One code per cool-down period for the same phone + purpose.
        var latest = await otps
            .Where(x => x.PhoneNumber == phone && x.Purpose == purpose)
            .OrderByDescending(x => x.Id)
            .Select(x => (DateTime?)x.CreatedAt)
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false);
        if (latest is { } last && last > now.AddSeconds(-settings.ResendCooldownSeconds))
        {
            throw IdentityErrors.TooManyRequests(last.AddSeconds(settings.ResendCooldownSeconds) - now);
        }

        var hourAgo = now.AddHours(-1);
        var samePhone = otps.Where(x => x.PhoneNumber == phone && x.CreatedAt > hourAgo);
        await LimitAsync(samePhone, settings.MaxPerPhonePerHour, now, ct).ConfigureAwait(false);
        if (!string.IsNullOrEmpty(ipAddress))
        {
            var sameIp = otps.Where(x => x.RequestIp == ipAddress && x.CreatedAt > hourAgo);
            await LimitAsync(sameIp, settings.MaxPerIpPerHour, now, ct).ConfigureAwait(false);
        }

        if (!string.IsNullOrEmpty(deviceId))
        {
            var sameDevice = otps.Where(x => x.DeviceId == deviceId && x.CreatedAt > hourAgo);
            await LimitAsync(sameDevice, settings.MaxPerDevicePerHour, now, ct).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// At most <paramref name="max"/> rows in the last hour. Retry-After is when the oldest counted row ages out.
    /// </summary>
    private static async Task LimitAsync(IQueryable<OtpRequest> lastHour, int max, DateTime now, CancellationToken ct)
    {
        var times = await lastHour
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => x.CreatedAt)
            .Take(max)
            .ToListAsync(ct)
            .ConfigureAwait(false);
        if (times.Count >= max)
        {
            throw IdentityErrors.TooManyRequests(times[^1].AddHours(1) - now);
        }
    }

    private static AppException Validation(string field, string code) =>
        new(ErrorKind.BusinessRule, ErrorCodes.ValidationFailed, "Please check the highlighted fields.",
            new Dictionary<string, string[]> { [field] = [code] });
}
