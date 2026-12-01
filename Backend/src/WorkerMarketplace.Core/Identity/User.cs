using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Identity;

/// <summary>idn.Users — every person who signs in: customers, providers and staff.</summary>
public sealed class User : AuditedEntity
{
    public long Id { get; set; }

    /// <summary>ID shown in the API; never the numeric Id.</summary>
    public Guid PublicId { get; set; } = Guid.CreateVersion7();

    /// <summary>International format, e.g. +9779812345678. Null after anonymisation.</summary>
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
