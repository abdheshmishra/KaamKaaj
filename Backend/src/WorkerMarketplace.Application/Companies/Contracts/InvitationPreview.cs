using WorkerMarketplace.Application.Files.Contracts;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Companies.Contracts;

/// <summary>
/// What the invitation link shows. Company details are filled only while the invitation is pending; otherwise only
/// the status is given.
/// </summary>
public sealed record InvitationPreview(
    InvitationStatus Status,
    string? CompanyTradeName,
    FileLink? Logo,
    IReadOnlyList<BadgeType>? Badges,
    DateTime? InvitedAtUtc,
    DateTime? ExpiresAtUtc);
