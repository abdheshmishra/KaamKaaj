using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Providers;

/// <summary>Who is calling, as the provider services need it.</summary>
internal static class CurrentUserExtensions
{
    /// <summary>The signed-in user's id; a request without one is answered with "sign in required".</summary>
    public static long RequireUserId(this ICurrentUser currentUser) =>
        currentUser.UserId ?? throw IdentityErrors.SignInRequired();

    /// <summary>The role written to the audit log for an applicant's own actions.</summary>
    public static string ApplicantRole(this ICurrentUser currentUser) => currentUser.Role ?? "Applicant";

    /// <summary>The role written to the audit log for staff actions.</summary>
    public static string StaffRole(this ICurrentUser currentUser) => currentUser.Role ?? "Staff";
}
