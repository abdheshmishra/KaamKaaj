using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Payments;

/// <summary>
/// pay.Commissions — the platform's share of one booking, worked out with the percent in force when it was booked
/// (FR-PAY-008). Only on the job price and inspection fees, never on cancellation or visit fees (FR-PAY-018).
/// </summary>
public sealed class Commission : AuditedEntity
{
    public long BookingId { get; set; }
    public decimal CommissionPercent { get; set; }
    public decimal GrossAmount { get; set; }
    public decimal CommissionAmount { get; set; }
    public decimal NetAmount { get; set; }
    public CommissionCollection CollectionMethod { get; set; }
    public CommissionStatus Status { get; set; }
}
