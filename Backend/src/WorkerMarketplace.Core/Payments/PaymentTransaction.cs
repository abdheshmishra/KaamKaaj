using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Payments;

/// <summary>
/// pay.PaymentTransactions — every exchange with the payment company, kept as it happened (append-only). The same
/// company reference and kind can be stored only once, so a repeated callback can't be counted twice (FR-PAY-004).
/// </summary>
public sealed class PaymentTransaction : CreationAuditedEntity
{
    public long Id { get; set; }
    public long PaymentId { get; set; }
    public PaymentTransactionKind Kind { get; set; }
    public PaymentGateway Gateway { get; set; }

    /// <summary>The payment company's own reference for the transaction.</summary>
    public string? GatewayReference { get; set; }

    /// <summary>The payment company's status word, as it sent it.</summary>
    public string Status { get; set; } = "";

    public decimal? Amount { get; set; }

    /// <summary>What was sent or received, with any secret removed first.</summary>
    public string? PayloadJson { get; set; }

    public DateTime ReceivedAt { get; set; }
}
