namespace WorkerMarketplace.Core.Identity;

/// <summary>
/// Account status. Stored as text and listed in a CHECK constraint, so renaming a value needs a migration.
/// </summary>
public enum UserStatus
{
    PendingProfile,
    Active,
    Restricted,
    Suspended,
    Deactivated,
    Anonymised,
}
