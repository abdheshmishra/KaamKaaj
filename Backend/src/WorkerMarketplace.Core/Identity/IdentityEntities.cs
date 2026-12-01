using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Identity;

// Identity and access tables (SCHEMA_TABLES §1, schema "idn"). Business behaviour (login, OTP, roles) is added
// with the identity feature; for now these classes describe the stored data.

/// <summary>idn.Users — every person who signs in: customers, providers and staff.</summary>
public sealed class User : AuditedEntity
{
    public long Id { get; set; }

    /// <summary>ID shown in the API; never the numeric Id.</summary>
    public Guid PublicId { get; set; } = Guid.CreateVersion7();

    /// <summary>E.164, e.g. +9779812345678. Null after anonymisation.</summary>
    public string? PhoneNumber { get; set; }
    public DateTime? PhoneVerifiedAt { get; set; }
    public string? FullName { get; set; }
    public string? Email { get; set; }
    public string PreferredLanguage { get; set; } = "en";
    public UserStatus Status { get; set; } = UserStatus.PendingProfile;
    public bool IsStaff { get; set; }

    /// <summary>Staff only (password login).</summary>
    public string? PasswordHash { get; set; }
    public bool MustChangePassword { get; set; }
    public byte FailedLoginCount { get; set; }
    public DateTime? LockedUntil { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public DateTime? DeletionRequestedAt { get; set; }
    public DateTime? AnonymisedAt { get; set; }

    public byte[] RowVersion { get; set; } = [];
}

/// <summary>idn.Roles — seeded reference data, no standard columns.</summary>
public sealed class Role
{
    public RoleId Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
}

/// <summary>idn.UserRoles — a user can hold several roles; the active one is chosen per session.</summary>
public sealed class UserRole : AuditedEntity
{
    public long UserId { get; set; }
    public RoleId RoleId { get; set; }
    public DateTime GrantedAt { get; set; }
    public DateTime? RevokedAt { get; set; }
}

/// <summary>idn.Permissions — staff permissions (seeded), e.g. <c>kyc.review</c>.</summary>
public sealed class Permission : AuditedEntity
{
    public short Id { get; set; }
    public string Code { get; set; } = "";
    public string Description { get; set; } = "";
}

/// <summary>idn.StaffPermissions — grant history; only the revoke columns may change.</summary>
public sealed class StaffPermission : CreationAuditedEntity
{
    public long Id { get; set; }
    public long UserId { get; set; }
    public short PermissionId { get; set; }
    public long GrantedByUserId { get; set; }
    public DateTime GrantedAt { get; set; }
    public long? RevokedByUserId { get; set; }
    public DateTime? RevokedAt { get; set; }
}

/// <summary>idn.OtpRequests — one row per code sent. Only a keyed hash of the code is stored.</summary>
public sealed class OtpRequest : CreationAuditedEntity
{
    public long Id { get; set; }
    public string PhoneNumber { get; set; } = "";
    public long? UserId { get; set; }
    public OtpPurpose Purpose { get; set; }
    public byte[] CodeHash { get; set; } = [];
    public DateTime ExpiresAt { get; set; }
    public byte AttemptCount { get; set; }
    public byte MaxAttempts { get; set; } = 5;
    public DateTime? ConsumedAt { get; set; }
    public DateTime? InvalidatedAt { get; set; }
    public string? RequestIp { get; set; }
    public string? DeviceId { get; set; }
}

/// <summary>idn.StaffPasswordLinks — set-up / reset links for staff passwords (token stored as a hash).</summary>
public sealed class StaffPasswordLink : AuditedEntity
{
    public long Id { get; set; }
    public long UserId { get; set; }
    public StaffPasswordLinkPurpose Purpose { get; set; }
    public byte[] TokenHash { get; set; } = [];
    public DateTime ExpiresAt { get; set; }
    public DateTime? UsedAt { get; set; }
    public long IssuedByUserId { get; set; }
}

/// <summary>idn.UserSessions — one signed-in device/app.</summary>
public sealed class UserSession : AuditedEntity
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public long UserId { get; set; }
    public RoleId ActiveRoleId { get; set; }
    public ClientApp App { get; set; }
    public string? DeviceName { get; set; }
    public string? Platform { get; set; }
    public DateTime LastSeenAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public string? RevokedReason { get; set; }
}

/// <summary>idn.RefreshTokens — rotated on every use; only the hash is stored.</summary>
public sealed class RefreshToken : CreationAuditedEntity
{
    public long Id { get; set; }
    public long SessionId { get; set; }
    public long UserId { get; set; }
    public byte[] TokenHash { get; set; } = [];
    public Guid FamilyId { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? UsedAt { get; set; }
    public long? ReplacedByTokenId { get; set; }
    public DateTime? RevokedAt { get; set; }
}

/// <summary>idn.TermsAcceptances — permanent record of what a user agreed to, and when.</summary>
public sealed class TermsAcceptance : CreationAuditedEntity
{
    public long Id { get; set; }
    public long UserId { get; set; }
    public TermsDocumentType DocumentType { get; set; }
    public string DocumentVersion { get; set; } = "";
    public bool ConfirmedOver18 { get; set; }
    public DateTime AcceptedAt { get; set; }
    public string? IpAddress { get; set; }
}

/// <summary>idn.DeviceTokens — push notification addresses.</summary>
public sealed class DeviceToken : AuditedEntity
{
    public long Id { get; set; }
    public long UserId { get; set; }
    public long? SessionId { get; set; }
    public ClientApp App { get; set; }
    public string Platform { get; set; } = "";
    public string Token { get; set; } = "";
    public DateTime LastSeenAt { get; set; }
    public DateTime? DisabledAt { get; set; }
}

/// <summary>idn.NotificationPreferences — one row per user.</summary>
public sealed class NotificationPreference : AuditedEntity
{
    public long UserId { get; set; }
    public bool MarketingOptIn { get; set; }
}
