namespace WorkerMarketplace.Core.Identity;

/// <summary>Why a one-time code was sent.</summary>
public enum OtpPurpose
{
    Login,
    PhoneChangeOld,
    PhoneChangeNew,
    AccountDeletion,
    StaffLogin,
}
