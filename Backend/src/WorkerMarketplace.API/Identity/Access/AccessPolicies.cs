namespace WorkerMarketplace.API.Identity.Access;

/// <summary>
/// Policy names. Every endpoint names one; endpoints without one require a signed-in, non-suspended user (the
/// fallback policy). Anonymous endpoints say so with <c>[AllowAnonymous]</c>.
/// </summary>
public static class AccessPolicies
{
    public const string Customer = "Customer";
    public const string Provider = "Provider";
    public const string ProviderApplicant = "ProviderApplicant";
    public const string ProviderWorker = "ProviderWorker";
    public const string CompanyAdmin = "CompanyAdmin";
    public const string CompanyMember = "CompanyMember";

    /// <summary>Any signed-in customer or provider person, never staff (booking chat).</summary>
    public const string Marketplace = "Marketplace";

    /// <summary>Reviews received: approved individual workers and company admins, or active company members.</summary>
    public const string ProviderReviews = "ProviderReviews";

    /// <summary>Any signed-in staff member (admin or support agent), whatever their permissions.</summary>
    public const string AnyStaff = "AnyStaff";

    /// <summary>Support agents: staff with <c>cases.assigned</c>.</summary>
    public const string Support = StaffPrefix + "cases.assigned";

    /// <summary><c>Staff:&lt;permission&gt;</c>, e.g. <c>[Authorize(Policy = "Staff:kyc.review")]</c>.</summary>
    public const string StaffPrefix = "Staff:";
}
