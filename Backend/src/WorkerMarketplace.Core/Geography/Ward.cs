using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Geography;

/// <summary>
/// geo.Wards — the "area" used everywhere: addresses, provider service areas and matching.
/// SQL Server keeps the history of every change (temporal table).
/// </summary>
public sealed class Ward : AuditedEntity
{
    public int Id { get; set; }
    public int MunicipalityId { get; set; }
    public byte WardNo { get; set; }

    /// <summary>Admins switch pilot areas on and off.</summary>
    public bool IsEnabled { get; set; }
}
