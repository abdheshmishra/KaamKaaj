using WorkerMarketplace.Application.Companies.Contracts;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Companies;

/// <summary>How invitations are shown, and when a pending invitation counts as expired.</summary>
internal static class InvitationViews
{
    /// <summary>A pending invitation past its expiry time is expired, even before the row is updated.</summary>
    public static InvitationStatus CurrentStatus(CompanyInvitation invitation, DateTime nowUtc) =>
        invitation.Status == InvitationStatus.Pending && invitation.ExpiresAt <= nowUtc
            ? InvitationStatus.Expired
            : invitation.Status;

    /// <summary>
    /// Stores the expiry on a pending invitation that has run out. Returns true when the row was changed.
    /// </summary>
    public static bool MarkExpiredIfDue(CompanyInvitation invitation, DateTime nowUtc)
    {
        if (CurrentStatus(invitation, nowUtc) != InvitationStatus.Expired || invitation.Status == InvitationStatus.Expired)
        {
            return false;
        }

        invitation.Status = InvitationStatus.Expired;
        return true;
    }

    public static InvitationItem ItemOf(CompanyInvitation invitation, DateTime nowUtc) =>
        new(invitation.PublicId, invitation.DisplayName, MaskedPhone(invitation.PhoneNumber),
            CurrentStatus(invitation, nowUtc), invitation.CreatedAt, invitation.ExpiresAt);

    /// <summary>"+9779812345678" becomes "+977 98XX-XXX-678".</summary>
    public static string MaskedPhone(string e164) => "+977 " + PhoneMask.Mask(e164);
}
