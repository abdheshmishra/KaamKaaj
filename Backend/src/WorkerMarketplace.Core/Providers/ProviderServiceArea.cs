using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Providers;

/// <summary>prv.ProviderServiceAreas — wards a provider works in.</summary>
public sealed class ProviderServiceArea : AuditedEntity
{
    public long ProviderId { get; set; }
    public int WardId { get; set; }

    /// <summary>False when the provider stops serving this ward; the row is kept as history.</summary>
    public bool IsActive { get; set; } = true;
}
