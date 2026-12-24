using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.API.Identity.Access;

/// <summary>Builds the named policies, including any <c>Staff:&lt;permission&gt;</c> on demand.</summary>
internal sealed class AccessPolicyProvider(IOptions<AuthorizationOptions> options)
    : DefaultAuthorizationPolicyProvider(options)
{
    public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        ArgumentNullException.ThrowIfNull(policyName);
        var prefix = AccessPolicies.StaffPrefix;
        if (policyName.StartsWith(prefix, StringComparison.Ordinal) && policyName.Length > prefix.Length)
        {
            return SignedInPolicy()
                .AddRequirements(new ActiveRoleRequirement(RoleId.Admin, RoleId.SupportAgent))
                .AddRequirements(new StaffPermissionRequirement(policyName[prefix.Length..]))
                .Build();
        }

        return await base.GetPolicyAsync(policyName).ConfigureAwait(false);
    }

    /// <summary>Signed in and the account status allows the endpoint.</summary>
    internal static AuthorizationPolicyBuilder SignedInPolicy() =>
        new AuthorizationPolicyBuilder().RequireAuthenticatedUser().AddRequirements(new AccountStatusRequirement());

    internal static void AddNamedPolicies(AuthorizationOptions options)
    {
        // Plain [Authorize] = signed in and not suspended. Controller actions that name no policy get this too
        // (RequireSignInByDefault), so an endpoint that forgets its policy is still protected.
        options.DefaultPolicy = SignedInPolicy().Build();

        options.AddPolicy(AccessPolicies.Customer, SignedInPolicy()
            .AddRequirements(new ActiveRoleRequirement(RoleId.Customer))
            .Build());
        options.AddPolicy(AccessPolicies.Provider, SignedInPolicy()
            .AddRequirements(new ActiveRoleRequirement(RoleId.IndividualWorker, RoleId.CompanyAdmin))
            .AddRequirements(new ProviderRequirement(ProviderCheck.ApprovedProvider))
            .Build());
        options.AddPolicy(AccessPolicies.ProviderApplicant, SignedInPolicy()
            .AddRequirements(new NotStaffRequirement())
            .Build());
        options.AddPolicy(AccessPolicies.ProviderWorker, SignedInPolicy()
            .AddRequirements(
                new ActiveRoleRequirement(RoleId.IndividualWorker, RoleId.CompanyAdmin, RoleId.CompanyMember))
            .AddRequirements(new ProviderRequirement(ProviderCheck.CanDoJobs))
            .Build());
        options.AddPolicy(AccessPolicies.CompanyAdmin, SignedInPolicy()
            .AddRequirements(new ActiveRoleRequirement(RoleId.CompanyAdmin))
            .AddRequirements(new ProviderRequirement(ProviderCheck.ApprovedProvider))
            .Build());
        options.AddPolicy(AccessPolicies.ProviderReviews, SignedInPolicy()
            .AddRequirements(
                new ActiveRoleRequirement(RoleId.IndividualWorker, RoleId.CompanyAdmin, RoleId.CompanyMember))
            .AddRequirements(new ProviderRequirement(ProviderCheck.ApprovedOrMember))
            .Build());
        options.AddPolicy(AccessPolicies.Marketplace, SignedInPolicy()
            .AddRequirements(new NotStaffRequirement())
            .Build());
        options.AddPolicy(AccessPolicies.AnyStaff, SignedInPolicy()
            .AddRequirements(new ActiveRoleRequirement(RoleId.Admin, RoleId.SupportAgent))
            .Build());
        options.AddPolicy(AccessPolicies.CompanyMember, SignedInPolicy()
            .AddRequirements(new ActiveRoleRequirement(RoleId.CompanyMember))
            .AddRequirements(new ProviderRequirement(ProviderCheck.ActiveMembership))
            .Build());
    }
}
