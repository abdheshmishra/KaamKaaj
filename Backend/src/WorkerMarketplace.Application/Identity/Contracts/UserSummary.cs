using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity.Contracts;

/// <summary>The signed-in user, as returned with a new sign-in.</summary>
public sealed record UserSummary(
    Guid UserId,
    UserStatus Status,
    bool ProfileComplete,
    IReadOnlyList<RoleSummary> Roles,
    RoleId ActiveRole);
