using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity.Contracts;

/// <summary>
/// Body of POST /auth/send-otp. Phone sign-in sends <c>Phone</c>; a staff "send the code again" sends the
/// <c>ChallengeId</c> from the password step instead.
/// </summary>
public sealed record SendOtpRequest(OtpPurpose Purpose, string? Phone, string? DeviceId, string? ChallengeId = null);
