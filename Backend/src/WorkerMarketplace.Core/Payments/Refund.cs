using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Payments;

/// <summary>
/// pay.Refunds — money given back on a paid item. Approved by an admin with permission (FR-PAY-010); online ones go
/// back through the payment company, cash ones are a manual transfer with a reference (FR-PAY-014). Who bears it
/// decides the ledger (FR-PAY-017).
/// </summary>
public sealed class Refund : AuditedEntity
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public long PaymentId { get; set; }
    public long BookingId { get; set; }
    public long? CaseId { get; set; }
    public decimal Amount { get; set; }
    public RefundMethod Method { get; set; }
    public string? ManualTransferRef { get; set; }
    public RefundStatus Status { get; set; }
    public FaultParty FaultParty { get; set; }
    public long? ApprovedByUserId { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public DateTime? ProcessedAt { get; set; }
    public bool RecoverFromProvider { get; set; }
    public int? ReasonCodeId { get; set; }
    public string? Note { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
