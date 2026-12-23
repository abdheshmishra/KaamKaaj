using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Payments;

/// <summary>
/// pay.CashCommissionSettlements — commission a provider owed on cash jobs, settled: taken from a payout or paid to the
/// platform another way (D-014, FR-PAY-009).
/// </summary>
public sealed class CashCommissionSettlement : AuditedEntity
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public long ProviderId { get; set; }
    public decimal Amount { get; set; }
    public SettlementMethod Method { get; set; }
    public long? PayoutId { get; set; }
    public string? Reference { get; set; }
    public long RecordedByUserId { get; set; }
    public DateTime RecordedAt { get; set; }
}
