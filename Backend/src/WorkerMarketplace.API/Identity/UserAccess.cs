using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.API.Identity;

/// <summary>What the access rules need to know about a user, as currently stored.</summary>
public sealed record UserAccess(
    long Id,
    UserStatus Status,
    bool IsStaff,
    IReadOnlyList<RoleId> Roles,
    IReadOnlyList<string> Permissions);
