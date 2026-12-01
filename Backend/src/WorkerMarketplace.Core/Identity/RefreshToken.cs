using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Identity;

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
