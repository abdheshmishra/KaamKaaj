using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity;

/// <summary>Role groups and account facts shared by sign-in and session handling.</summary>
internal static class AccountRules
{
    public static readonly RoleId[] ProviderRoles =
        [RoleId.IndividualWorker, RoleId.CompanyAdmin, RoleId.CompanyMember];

    public static readonly RoleId[] StaffRoles = [RoleId.Admin, RoleId.SupportAgent];

    public static bool IsProfileComplete(User user) =>
        user.Status != UserStatus.PendingProfile && user.FullName is not null;
}
