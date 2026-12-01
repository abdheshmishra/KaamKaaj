namespace WorkerMarketplace.Core.Identity;

// Stored as text (varchar(30)) with a CHECK constraint listing these exact names (SCHEMA_TABLES conventions).
// Renaming a value is a database change: add a migration.

/// <summary>Account status (FR-AUTH-007/012).</summary>
public enum UserStatus
{
    PendingProfile,
    Active,
    Restricted,
    Suspended,
    Deactivated,
    Anonymised,
}

public enum OtpPurpose
{
    Login,
    PhoneChangeOld,
    PhoneChangeNew,
    AccountDeletion,
    StaffLogin,
}

public enum StaffPasswordLinkPurpose
{
    SetUp,
    Reset,
}

/// <summary>Which app a session or device belongs to.</summary>
public enum ClientApp
{
    CustomerApp,
    ProviderApp,
    CustomerWeb,
    ProviderWeb,
    AdminWeb,
}

public enum TermsDocumentType
{
    Terms,
    Privacy,
    ProviderAgreement,
}

/// <summary>Fixed role IDs (idn.Roles is seeded, not identity).</summary>
public enum RoleId : short
{
    Customer = 1,
    IndividualWorker = 2,
    CompanyAdmin = 3,
    CompanyMember = 4,
    Admin = 5,
    SupportAgent = 6,
}

/// <summary>Allowed values of short code columns that are not enums.</summary>
public static class IdentityCodes
{
    public static readonly string[] Languages = ["en", "ne"];
    public static readonly string[] DevicePlatforms = ["android", "ios", "web"];
}
