using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Providers;

/// <summary>prv.ProviderServices — what a provider offers and their rate (history kept).</summary>
public sealed class ProviderService : AuditedEntity
{
    public long ProviderId { get; set; }
    public int ServiceId { get; set; }
    public decimal? Rate { get; set; }
    public RateStatus RateStatus { get; set; } = RateStatus.Active;
    public bool IsActive { get; set; } = true;
    public byte[] RowVersion { get; set; } = [];
}
