using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity.Contracts;

/// <summary>Body of PUT /auth/me/active-role.</summary>
public sealed record SwitchRoleRequest(RoleId? Role);
