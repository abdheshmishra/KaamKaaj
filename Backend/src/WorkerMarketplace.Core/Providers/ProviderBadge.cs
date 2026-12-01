using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Providers;

/// <summary>prv.ProviderBadges — trust labels shown on a provider's profile.</summary>
public sealed class ProviderBadge : AuditedEntity
{
    public long Id { get; set; }
    public long ProviderId { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public BadgeType Badge { get; set; }
    public int? CategoryId { get; set; }
    public long? GrantedByUserId { get; set; }
    public DateTime GrantedAt { get; set; }
    public string? EvidenceNote { get; set; }
    public DateTime? RevokedAt { get; set; }
    public long? RevokedByUserId { get; set; }
}
