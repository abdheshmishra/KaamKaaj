using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity.Contracts;

/// <summary>
/// Answer to GET /auth/me: who the caller is and what they can do. Booking, payment, case and provider details are
/// added when those modules exist.
/// </summary>
public sealed record MeResponse(
    Guid UserId,
    string? Phone,
    string? FullName,
    string PreferredLanguage,
    UserStatus Status,
    bool IsStaff,
    bool ProfileComplete,
    TermsStatus Terms,
    MeRestriction? Restriction,
    IReadOnlyList<RoleSummary> Roles,
    RoleId ActiveRole,
    IReadOnlyList<object> Outstanding,
    IReadOnlyList<object> DeletionBlockers,
    bool CanRequestDeletion,
    IReadOnlyList<string> Permissions,
    bool MustChangePassword);

/// <summary>
/// The current Terms and Privacy versions, and whether the user still has to accept them (or confirm their age).
/// </summary>
public sealed record TermsStatus(
    IReadOnlyDictionary<string, string> RequiredVersions, bool AcceptanceRequired, bool AgeConfirmed18);

/// <summary>A-06: why the account is limited (the reason list's label, in the person's language) and since / until when.</summary>
public sealed record MeRestriction(string Reason, DateTime Since, DateTime? EndsAt);
