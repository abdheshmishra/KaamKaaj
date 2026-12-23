using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Payments;

/// <summary>
/// pay.ReconciliationExceptions — a difference found by the daily comparison with the payment company's report, or a
/// cash mismatch, waiting for an admin (FR-PAY-012).
/// </summary>
#pragma warning disable CA1711 // A database record named after the table, not an Exception type.
public sealed class ReconciliationException : AuditedEntity
#pragma warning restore CA1711
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public DateOnly RunDate { get; set; }
    public PaymentGateway? Gateway { get; set; }
    public string? GatewayReference { get; set; }
    public long? PaymentId { get; set; }
    public ReconciliationExceptionType ExceptionType { get; set; }
    public decimal? PlatformAmount { get; set; }
    public decimal? GatewayAmount { get; set; }
    public ReconciliationStatus Status { get; set; }
    public long? ResolvedByUserId { get; set; }
    public string? ResolutionNote { get; set; }
}
