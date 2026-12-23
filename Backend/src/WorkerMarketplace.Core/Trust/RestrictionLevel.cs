namespace WorkerMarketplace.Core.Trust;

/// <summary>Restricted: can't start new work but can finish, pay and chat. Suspended: can't use the app.</summary>
public enum RestrictionLevel
{
    Restricted,
    Suspended,
}
