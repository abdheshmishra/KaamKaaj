using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Catalog;

/// <summary>
/// cat.CommissionRules — the platform's percentage per category. A change is a new row; the old row only gets
/// its end time. Bookings keep a copy of the percentage, so changes never affect existing bookings.
/// </summary>
public sealed class CommissionRule : CreationAuditedEntity
{
    public int Id { get; set; }
    public int CategoryId { get; set; }
    public decimal CommissionPercent { get; set; }
    public DateTime EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }
}
