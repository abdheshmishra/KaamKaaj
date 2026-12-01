using Microsoft.AspNetCore.Authorization;

namespace WorkerMarketplace.API.Identity.Access;

/// <summary>The user is a staff member who currently has this permission.</summary>
internal sealed class StaffPermissionRequirement(string permission) : IAuthorizationRequirement
{
    public string Permission { get; } = permission;
}
