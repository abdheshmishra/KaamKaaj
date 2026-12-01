using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity.Contracts;

/// <summary>Answer to GET /auth/staff/password-links/{token}, shown before the "choose a password" form.</summary>
public sealed record PasswordLinkInfo(
    StaffPasswordLinkPurpose Purpose,
    string MaskedEmail,
    DateTime ExpiresAtUtc,
    int PasswordMinLength);
