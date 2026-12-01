using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.API.Identity;

/// <summary>
/// Policy names from API_CONTRACT §3. Every endpoint names one; endpoints without one require a signed-in,
/// non-suspended user (fallback policy). Anonymous endpoints say so with <c>[AllowAnonymous]</c>.
/// </summary>
public static class AccessPolicies
{
    public const string Customer = "Customer";
    public const string Provider = "Provider";
    public const string ProviderApplicant = "ProviderApplicant";
    public const string ProviderWorker = "ProviderWorker";
    public const string CompanyAdmin = "CompanyAdmin";
    public const string CompanyMember = "CompanyMember";

    /// <summary>Support agents: staff with <c>cases.assigned</c>.</summary>
    public const string Support = StaffPrefix + "cases.assigned";

    /// <summary><c>Staff:&lt;permission&gt;</c>, e.g. <c>[Authorize(Policy = "Staff:kyc.review")]</c>.</summary>
    public const string StaffPrefix = "Staff:";
}

/// <summary>The endpoint stays usable for Suspended accounts (notice, paying outstanding amounts, support — FR-AUTH-012).</summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class AllowWhenSuspendedAttribute : Attribute;

/// <summary>Restricted accounts may not use this endpoint (creating bookings, accepting jobs, quoting — FR-AUTH-012).</summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class BlockWhenRestrictedAttribute : Attribute;

/// <summary>Server-side facts about the signed-in user, added after the token is checked (never part of the token).</summary>
public static class AccessClaims
{
    public const string Status = "wm:status";
    public const string IsStaff = "wm:staff";
    public const string HeldRole = "wm:holds";
    public const string CurrentPermission = "wm:can";
}

// ---------- requirements ----------

/// <summary>Suspended: only endpoints marked <see cref="AllowWhenSuspendedAttribute"/>. Restricted: not endpoints marked <see cref="BlockWhenRestrictedAttribute"/>.</summary>
internal sealed class AccountStatusRequirement : IAuthorizationRequirement;

/// <summary>The active role (token <c>role</c>) is one of these and the user still holds it.</summary>
internal sealed class ActiveRoleRequirement(params RoleId[] roles) : IAuthorizationRequirement
{
    public IReadOnlyList<RoleId> Roles { get; } = roles;
}

internal enum ProviderCheck
{
    ApprovedProvider,
    ActiveMembership,
    CanDoJobs,
}

/// <summary>A provider/company fact from <see cref="IProviderAccess"/>.</summary>
internal sealed class ProviderRequirement(ProviderCheck check) : IAuthorizationRequirement
{
    public ProviderCheck Check { get; } = check;
}

internal sealed class NotStaffRequirement : IAuthorizationRequirement;

internal sealed class StaffPermissionRequirement(string permission) : IAuthorizationRequirement
{
    public string Permission { get; } = permission;
}

// ---------- the checks ----------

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
        var status = Enum.TryParse<UserStatus>(user.FindFirstValue(AccessClaims.Status), out var s) ? s : UserStatus.Active;
        var activeRole = Enum.TryParse<RoleId>(user.FindFirstValue(AuthClaims.Role), out var r) ? r : (RoleId?)null;
        var heldRoles = user.FindAll(AccessClaims.HeldRole).Select(c => c.Value).ToHashSet();
        var userId = long.TryParse(user.FindFirstValue(AuthClaims.InternalUserId), out var id) ? id : 0;

        foreach (var requirement in context.PendingRequirements.ToList())
        {
            switch (requirement)
            {
                case AccountStatusRequirement:
                    if (status == UserStatus.Suspended && metadata?.GetMetadata<AllowWhenSuspendedAttribute>() is null)
                    {
                        Fail(context, ErrorCodes.AccountSuspended);
                    }
                    else if (status == UserStatus.Restricted && metadata?.GetMetadata<BlockWhenRestrictedAttribute>() is not null)
                    {
                        Fail(context, ErrorCodes.AccountRestricted);
                    }
                    else
                    {
                        context.Succeed(requirement);
                    }

                    break;

                case ActiveRoleRequirement roles:
                    if (activeRole is { } role && roles.Roles.Contains(role) && heldRoles.Contains(role.ToString()))
                    {
                        context.Succeed(requirement);
                    }
                    else
                    {
                        Fail(context, ErrorCodes.Forbidden);
                    }

                    break;

                case ProviderRequirement provider:
                    var ok = provider.Check switch
                    {
                        ProviderCheck.ApprovedProvider => await providers.IsApprovedProviderAsync(userId, default).ConfigureAwait(false),
                        ProviderCheck.ActiveMembership => await providers.HasActiveMembershipAsync(userId, default).ConfigureAwait(false),
                        _ => await providers.CanDoJobsAsync(userId, default).ConfigureAwait(false),
                    };
                    if (ok)
                    {
                        context.Succeed(requirement);
                    }
                    else
                    {
                        Fail(context, provider.Check == ProviderCheck.ActiveMembership ? ErrorCodes.Forbidden : ErrorCodes.ProviderNotApproved);
                    }

                    break;

                case NotStaffRequirement:
                    if (user.FindFirstValue(AccessClaims.IsStaff) == "true")
                    {
                        Fail(context, ErrorCodes.Forbidden);
                    }
                    else
                    {
                        context.Succeed(requirement);
                    }

                    break;

                case StaffPermissionRequirement staff:
                    // Checked against the user's CURRENT permissions, not the copy inside the token.
                    if (user.FindFirstValue(AccessClaims.IsStaff) == "true"
                        && user.FindAll(AccessClaims.CurrentPermission).Any(c => c.Value == staff.Permission))
                    {
                        context.Succeed(requirement);
                    }
                    else
                    {
                        Fail(context, ErrorCodes.Forbidden);
                    }

                    break;
            }
        }
    }

    private void Fail(AuthorizationHandlerContext context, string code) =>
        context.Fail(new AuthorizationFailureReason(this, code));
}

/// <summary>Builds the named policies, including any <c>Staff:&lt;permission&gt;</c> on demand.</summary>
internal sealed class AccessPolicyProvider(IOptions<AuthorizationOptions> options) : DefaultAuthorizationPolicyProvider(options)
{
    public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        ArgumentNullException.ThrowIfNull(policyName);
        if (policyName.StartsWith(AccessPolicies.StaffPrefix, StringComparison.Ordinal) && policyName.Length > AccessPolicies.StaffPrefix.Length)
        {
            return Base()
                .AddRequirements(new ActiveRoleRequirement(RoleId.Admin, RoleId.SupportAgent))
                .AddRequirements(new StaffPermissionRequirement(policyName[AccessPolicies.StaffPrefix.Length..]))
                .Build();
        }

        return await base.GetPolicyAsync(policyName).ConfigureAwait(false);
    }

    internal static AuthorizationPolicyBuilder Base() =>
        new AuthorizationPolicyBuilder().RequireAuthenticatedUser().AddRequirements(new AccountStatusRequirement());

    internal static void AddNamedPolicies(AuthorizationOptions options)
    {
        // Plain [Authorize] = signed in and not suspended. Controller actions that name no policy get this too
        // (RequireSignInByDefault), so an endpoint that forgets its policy is still protected.
        options.DefaultPolicy = Base().Build();

        options.AddPolicy(AccessPolicies.Customer, Base().AddRequirements(new ActiveRoleRequirement(RoleId.Customer)).Build());
        options.AddPolicy(AccessPolicies.Provider, Base()
            .AddRequirements(new ActiveRoleRequirement(RoleId.IndividualWorker, RoleId.CompanyAdmin))
            .AddRequirements(new ProviderRequirement(ProviderCheck.ApprovedProvider)).Build());
        options.AddPolicy(AccessPolicies.ProviderApplicant, Base().AddRequirements(new NotStaffRequirement()).Build());
        options.AddPolicy(AccessPolicies.ProviderWorker, Base()
            .AddRequirements(new ActiveRoleRequirement(RoleId.IndividualWorker, RoleId.CompanyAdmin, RoleId.CompanyMember))
            .AddRequirements(new ProviderRequirement(ProviderCheck.CanDoJobs)).Build());
        options.AddPolicy(AccessPolicies.CompanyAdmin, Base()
            .AddRequirements(new ActiveRoleRequirement(RoleId.CompanyAdmin))
            .AddRequirements(new ProviderRequirement(ProviderCheck.ApprovedProvider)).Build());
        options.AddPolicy(AccessPolicies.CompanyMember, Base()
            .AddRequirements(new ActiveRoleRequirement(RoleId.CompanyMember))
            .AddRequirements(new ProviderRequirement(ProviderCheck.ActiveMembership)).Build());
    }
}

/// <summary>
/// 403 answers as Problem Details with the most useful code: ACCOUNT_SUSPENDED, ACCOUNT_RESTRICTED, FORBIDDEN (wrong
/// role / permission) or PROVIDER_NOT_APPROVED. 401 answers are written by the token check.
/// </summary>
internal sealed class AccessDeniedWriter(IProblemDetailsService problems) : IAuthorizationMiddlewareResultHandler
{
    private static readonly string[] Priority =
        [ErrorCodes.AccountSuspended, ErrorCodes.AccountRestricted, ErrorCodes.Forbidden, ErrorCodes.ProviderNotApproved];

    private readonly AuthorizationMiddlewareResultHandler _default = new();

    public async Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy,
        PolicyAuthorizationResult authorizeResult)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(authorizeResult);
        if (!authorizeResult.Forbidden)
        {
            await _default.HandleAsync(next, context, policy, authorizeResult).ConfigureAwait(false);
            return;
        }

        var reasons = authorizeResult.AuthorizationFailure?.FailureReasons.Select(r => r.Message).ToHashSet() ?? [];
        var code = Priority.FirstOrDefault(reasons.Contains) ?? ErrorCodes.Forbidden;
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status403Forbidden,
            Title = code switch
            {
                ErrorCodes.AccountSuspended => "Your account is suspended. You can view the notice, pay outstanding amounts and contact support.",
                ErrorCodes.AccountRestricted => "Your account is restricted, so this action isn't available.",
                ErrorCodes.ProviderNotApproved => "Your provider account isn't approved yet.",
                _ => "You don't have access to this.",
            },
        };
        problem.Extensions["code"] = code;
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await problems.WriteAsync(new ProblemDetailsContext { HttpContext = context, ProblemDetails = problem }).ConfigureAwait(false);
    }
}

/// <summary>
/// Every controller action without <c>[Authorize]</c> or <c>[AllowAnonymous]</c> requires sign-in. Applied to our own
/// actions only, so unknown addresses still answer 404 (not 401).
/// </summary>
internal sealed class RequireSignInByDefault : Microsoft.AspNetCore.Mvc.ApplicationModels.IApplicationModelConvention
{
    public void Apply(Microsoft.AspNetCore.Mvc.ApplicationModels.ApplicationModel application)
    {
        ArgumentNullException.ThrowIfNull(application);
        foreach (var controller in application.Controllers)
        {
            var controllerDecides = controller.Attributes.Any(a => a is IAuthorizeData or IAllowAnonymous);
            foreach (var action in controller.Actions)
            {
                if (controllerDecides || action.Attributes.Any(a => a is IAuthorizeData or IAllowAnonymous))
                {
                    continue;
                }

                foreach (var selector in action.Selectors)
                {
                    selector.EndpointMetadata.Add(new AuthorizeAttribute());
                }
            }
        }
    }
}
