using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Companies.Contracts;

/// <summary>The company's members and its open invitations.</summary>
public sealed record CompanyTeam(IReadOnlyList<MemberItem> Members, IReadOnlyList<InvitationItem> Invitations);

/// <summary>
/// One member as the company admin sees them. ID documents are never included; only the status of the ID check.
/// </summary>
public sealed record MemberItem(
    Guid MemberId,
    Guid UserId,
    string? FullName,
    string Phone,
    MemberRole MemberRole,
    bool IsOwner,
    MemberStatus Status,
    string KycStatus,
    bool CanBeAssigned,
    bool IsOnDuty,
    bool DayOffToday,
    int UpcomingJobCount,
    int CompletedJobCount,
    decimal? RatingAverageOnJobs,
    DateTime JoinedAtUtc,
    DateTime? DeactivatedAtUtc,
    bool IsYou);

public sealed record InvitationItem(
    Guid InvitationId,
    string? DisplayName,
    string MaskedPhone,
    InvitationStatus Status,
    DateTime InvitedAtUtc,
    DateTime ExpiresAtUtc);
