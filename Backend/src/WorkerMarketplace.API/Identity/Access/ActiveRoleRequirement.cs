using Microsoft.AspNetCore.Authorization;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.API.Identity.Access;

/// <summary>The active role (token <c>role</c>) is one of these and the user still holds it.</summary>
internal sealed class ActiveRoleRequirement(params RoleId[] roles) : IAuthorizationRequirement
{
    public IReadOnlyList<RoleId> Roles { get; } = roles;
}
