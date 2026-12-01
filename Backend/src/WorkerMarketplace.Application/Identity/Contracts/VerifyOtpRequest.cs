using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity.Contracts;

/// <summary>Body of POST /auth/verify-otp: the code plus details of the device that is signing in.</summary>
public sealed record VerifyOtpRequest(
    OtpPurpose Purpose,
    string? Phone,
    string? Code,
    ClientApp? App,
    string? DeviceName,
    string? Platform,
    string? DeviceId,
    string? ChallengeId = null);
