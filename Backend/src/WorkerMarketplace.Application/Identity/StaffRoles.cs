using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Application.Identity;

/// <summary>
/// Which permissions belong to which staff role (§15, UX-32). Support agents get exactly the fixed set; admins get at
/// least one admin permission and none of the support-only ones.
/// </summary>
public static class StaffRoles
{
    public const string Admin = "Admin";
    public const string SupportAgent = "SupportAgent";

    public static readonly IReadOnlySet<string> SupportSet =
        new HashSet<string>(StringComparer.Ordinal) { "cases.assigned", "bookings.view-limited", "chat.read-for-assigned-case" };

    public static string RoleOf(string permissionCode) => SupportSet.Contains(permissionCode) ? SupportAgent : Admin;

    /// <summary>The sidebar group of a permission (AD-16 groups them like the admin sidebar).</summary>
    public static string GroupOf(string code) => code switch
    {
        "dashboard.view" => "Overview",
        "kyc.review" => "Verification",
        "catalog.manage" or "pricing.manage" => "Catalog",
        "users.view" or "users.restrict" => "Users",
        "bookings.view" or "bookings.cancel" or "bookings.complete-manual" => "Bookings",
        "disputes.view" or "disputes.resolve" or "refunds.approve" => "Disputes",
        "payments.view" or "payments.reconcile" or "payouts.manage" => "Payments",
        "fraud.manage" or "reviews.moderate" => "Trust & Safety",
        "reports.view" => "Reports",
        "audit.view" => "Audit",
        "settings.manage" => "Settings",
        "staff.manage" => "Staff",
        _ => "Cases",
    };

    /// <summary>Throws 422 ROLE_PERMISSION_MISMATCH when the set doesn't fit the role or names an unknown code.</summary>
    public static void Check(string role, IReadOnlyCollection<string> permissions, IReadOnlySet<string> known)
    {
        var unknown = permissions.FirstOrDefault(p => !known.Contains(p));
        var fits = unknown is null && (role == SupportAgent
            ? permissions.Count == SupportSet.Count && permissions.All(SupportSet.Contains)
            : permissions.Count > 0 && permissions.All(p => !SupportSet.Contains(p)));
        if (!fits)
        {
            throw new AppException(ErrorKind.BusinessRule, StaffErrors.RolePermissionMismatch,
                role == SupportAgent
                    ? "Support agents get exactly the support permissions."
                    : "Admins need at least one admin permission and none of the support-only ones.")
                .WithDetail("unknownPermission", unknown);
        }
    }
}

public static class StaffErrors
{
    public const string RolePermissionMismatch = "ROLE_PERMISSION_MISMATCH";
    public const string SelfPermissionChange = "SELF_PERMISSION_CHANGE";
    public const string SelfActionNotAllowed = "SELF_ACTION_NOT_ALLOWED";
    public const string LastStaffManager = "LAST_STAFF_MANAGER";
    public const string DuplicateEmail = "DUPLICATE_EMAIL";
    public const string DuplicatePhone = "DUPLICATE_PHONE";
    public const string InvalidStateTransition = "INVALID_STATE_TRANSITION";
}
