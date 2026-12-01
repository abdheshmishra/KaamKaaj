using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Identity;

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
