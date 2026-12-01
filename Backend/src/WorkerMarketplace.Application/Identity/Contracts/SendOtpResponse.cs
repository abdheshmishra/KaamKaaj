namespace WorkerMarketplace.Application.Identity.Contracts;

/// <summary>Answer to POST /auth/send-otp: when the code expires and when another one may be asked for.</summary>
public sealed record SendOtpResponse(DateTime ExpiresAtUtc, DateTime ResendAvailableAtUtc, int CodeLength);
