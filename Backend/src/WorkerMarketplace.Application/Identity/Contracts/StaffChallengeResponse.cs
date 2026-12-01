namespace WorkerMarketplace.Application.Identity.Contracts;

/// <summary>Answer to staff step 1: the reference for step 2 and where the code was sent (masked).</summary>
public sealed record StaffChallengeResponse(
    string ChallengeId,
    string MaskedPhone,
    DateTime ExpiresAtUtc,
    DateTime ResendAvailableAtUtc);
