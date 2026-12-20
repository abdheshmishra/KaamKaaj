using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Application.Companies;

/// <summary>Error codes for company details, members and invitations.</summary>
public static class CompanyErrors
{
    public const string ReviewRequired = "REVIEW_REQUIRED";
    public const string InvitationAlreadyPending = "INVITATION_ALREADY_PENDING";
    public const string InviteeNotEligible = "INVITEE_NOT_ELIGIBLE";
    public const string InvitationNotPending = "INVITATION_NOT_PENDING";
    public const string InvitationPhoneMismatch = "INVITATION_PHONE_MISMATCH";
    public const string OwnPhone = "OWN_PHONE";
    public const string CannotDeactivateSelf = "CANNOT_DEACTIVATE_SELF";
    public const string CannotDeactivateOwner = "CANNOT_DEACTIVATE_OWNER";
    public const string MemberHasJobs = "MEMBER_HAS_JOBS";

    internal static AppException NotPending() =>
        new(ErrorKind.Conflict, InvitationNotPending, "This invitation is no longer open.");

    /// <summary>The company is never named, so the link can't be used to learn about it.</summary>
    internal static AppException PhoneMismatch() =>
        new(ErrorKind.Forbidden, InvitationPhoneMismatch, "This invitation was sent to a different number.");
}
