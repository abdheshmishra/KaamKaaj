using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Payments;

/// <summary>
/// pay.Payouts — what one provider is paid in one weekly run: what the platform owes them, less cash commission
/// they owe and provider-fault refunds. Held while their payout account is under review or missing (FR-PAY-020).
/// </summary>
public sealed class Payout : AuditedEntity
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public int PayoutRunId { get; set; }
    public long ProviderId { get; set; }

    /// <summary>Empty only on a Held line whose provider has no accepted account yet.</summary>
    public long? PayoutAccountId { get; set; }

    public decimal GrossPayable { get; set; }
    public decimal CashCommissionDeducted { get; set; }
    public decimal RefundRecoveryDeducted { get; set; }
    public decimal Amount { get; set; }
    public PayoutStatus Status { get; set; }
    public string? TransferRef { get; set; }
    public DateTime? PaidAt { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
