using WorkerMarketplace.Application.Common;

namespace WorkerMarketplace.Application.Identity.Contracts;

// Staff and permissions for admins with staff.manage (API_PAYMENTS_ADMIN_SUPPORT §15, step 10.1, D-114).

public sealed record PermissionItem(string Code, string Description, string Group, string Role);

public sealed record PermissionCatalogue(IReadOnlyList<PermissionItem> Items);

public sealed record StaffListItem(
    Guid UserPublicId,
    string? Name,
    string? Email,
    string Role,
    IReadOnlyList<string> Permissions,
    string Status,
    DateTime? LastLoginAtUtc,
    DateTime? LockedUntilUtc,
    bool PasswordSetupPending,
    bool IsMe);

public sealed record StaffList(IReadOnlyList<StaffListItem> Items, int Page, int PageSize, int TotalCount);

public sealed record PermissionChange(
    string Code,
    DateTime GrantedAtUtc,
    string? GrantedBy,
    DateTime? RevokedAtUtc,
    string? RevokedBy);

public sealed record StaffDetail(
    Guid UserPublicId,
    string? Name,
    string? Email,
    string? PhoneNumber,
    string Role,
    IReadOnlyList<string> Permissions,
    string Status,
    DateTime? LastLoginAtUtc,
    DateTime? LockedUntilUtc,
    int FailedLoginCount,
    bool PasswordSetupPending,
    bool IsMe,
    IReadOnlyList<PermissionChange> PermissionHistory,
    int OpenAssignedCases,
    string Etag);

public sealed record StaffCreateInput(
    string? FullName,
    string? Email,
    string? PhoneNumber,
    string? Role,
    IReadOnlyList<string>? Permissions,
    ReasonBlock? Reason);

public sealed record StaffCreated(StaffDetail Staff, string SetupLinkSentTo, DateTime SetupLinkExpiresAtUtc);

public sealed record StaffUpdateInput(
    string? FullName,
    string? PhoneNumber,
    IReadOnlyList<string>? Permissions,
    ReasonBlock? Reason);

public sealed record StaffUpdated(StaffDetail Staff, IReadOnlyList<string> Added, IReadOnlyList<string> Removed);

public sealed record StaffReasonInput(ReasonBlock? Reason);

public sealed record StaffDeactivated(string Status, int OpenCasesNeedingReassignment, string Etag);

public sealed record StaffReactivated(string Status, string SetupLinkSentTo, DateTime SetupLinkExpiresAtUtc, string Etag);

public sealed record StaffPasswordReset(string ResetLinkSentTo, DateTime ResetLinkExpiresAtUtc, int SessionsEnded);
