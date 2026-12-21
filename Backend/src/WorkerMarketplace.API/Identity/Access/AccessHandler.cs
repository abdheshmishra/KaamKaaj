using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.API.Identity.Access;

/// <summary>
/// Checks the access requirements against the signed-in user. A failed check records the error code that
/// <see cref="AccessDeniedWriter"/> sends back.
/// </summary>
internal sealed class AccessHandler(IProviderAccess providers) : IAuthorizationHandler
{
    public async Task HandleAsync(AuthorizationHandlerContext context)
    {
        var user = context.User;
        if (user.Identity?.IsAuthenticated != true)
        {
            return; // the authentication part of the policy answers 401
        }

        var metadata = (context.Resource as HttpContext)?.GetEndpoint()?.Metadata;
        foreach (var requirement in context.PendingRequirements.ToList())
        {
            if (!IsHandledHere(requirement))
            {
                continue;
            }

            var failureCode = await FailureCodeAsync(requirement, user, metadata).ConfigureAwait(false);
            if (failureCode is null)
            {
                context.Succeed(requirement);
            }
            else
            {
                context.Fail(new AuthorizationFailureReason(this, failureCode));
            }
        }
    }

    private static bool IsHandledHere(IAuthorizationRequirement requirement) =>
        requirement is AccountStatusRequirement
            or ActiveRoleRequirement
            or ProviderRequirement
            or NotStaffRequirement
            or StaffPermissionRequirement;

    /// <summary>Null when the requirement is met; otherwise the error code to answer with.</summary>
    private async Task<string?> FailureCodeAsync(IAuthorizationRequirement requirement, ClaimsPrincipal user,
        EndpointMetadataCollection? metadata) => requirement switch
    {
        AccountStatusRequirement => AccountStatusFailure(user, metadata),
        ActiveRoleRequirement roles => HoldsActiveRole(user, roles.Roles) ? null : ErrorCodes.Forbidden,
        ProviderRequirement provider => await ProviderFailureAsync(user, provider.Check).ConfigureAwait(false),
        NotStaffRequirement => IsStaff(user) ? ErrorCodes.Forbidden : null,
        StaffPermissionRequirement staff => HasCurrentPermission(user, staff.Permission) ? null : ErrorCodes.Forbidden,
        _ => null,
    };

    private static string? AccountStatusFailure(ClaimsPrincipal user, EndpointMetadataCollection? metadata)
    {
        var claim = user.FindFirstValue(AccessClaims.Status);
        var status = Enum.TryParse<UserStatus>(claim, out var parsed) ? parsed : UserStatus.Active;
        if (status == UserStatus.Suspended && metadata?.GetMetadata<AllowWhenSuspendedAttribute>() is null)
        {
            return ErrorCodes.AccountSuspended;
        }

        if (status == UserStatus.Restricted && metadata?.GetMetadata<BlockWhenRestrictedAttribute>() is not null)
        {
            return ErrorCodes.AccountRestricted;
        }

        return null;
    }

    private static bool HoldsActiveRole(ClaimsPrincipal user, IReadOnlyList<RoleId> allowedRoles)
    {
        if (!Enum.TryParse<RoleId>(user.FindFirstValue(AuthClaims.Role), out var activeRole))
        {
            return false;
        }

        var heldRoles = user.FindAll(AccessClaims.HeldRole).Select(claim => claim.Value).ToHashSet();
        return allowedRoles.Contains(activeRole) && heldRoles.Contains(activeRole.ToString());
    }

    private async Task<string?> ProviderFailureAsync(ClaimsPrincipal user, ProviderCheck check)
    {
        var userId = long.TryParse(user.FindFirstValue(AuthClaims.InternalUserId), out var id) ? id : 0;
        var passed = check switch
        {
            ProviderCheck.ApprovedProvider =>
                await providers.IsApprovedProviderAsync(userId, default).ConfigureAwait(false),
            ProviderCheck.ActiveMembership =>
                await providers.HasActiveMembershipAsync(userId, default).ConfigureAwait(false),
            ProviderCheck.ApprovedOrMember => user.FindFirstValue(AuthClaims.Role) == nameof(RoleId.CompanyMember)
                ? await providers.HasActiveMembershipAsync(userId, default).ConfigureAwait(false)
                : await providers.IsApprovedProviderAsync(userId, default).ConfigureAwait(false),
            _ => await providers.CanDoJobsAsync(userId, default).ConfigureAwait(false),
        };
        if (passed)
        {
            return null;
        }

        return check == ProviderCheck.ActiveMembership ? ErrorCodes.Forbidden : ErrorCodes.ProviderNotApproved;
    }

    private static bool IsStaff(ClaimsPrincipal user) => user.FindFirstValue(AccessClaims.IsStaff) == "true";

    /// <summary>Checked against the user's CURRENT permissions, not the copy inside the token.</summary>
    private static bool HasCurrentPermission(ClaimsPrincipal user, string permission) =>
        IsStaff(user) && user.FindAll(AccessClaims.CurrentPermission).Any(claim => claim.Value == permission);
}
