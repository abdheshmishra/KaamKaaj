using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Payments;

/// <summary>
/// pay.Payments — one amount the customer owes on a booking (the job, an inspection fee or a cancellation fee) and how
/// it was paid. Created by the server when the amount becomes due; never by the client (FR-PAY-003). Only one live
/// item per booking and purpose (filtered unique index).
/// </summary>
public sealed class Payment : AuditedEntity
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public long BookingId { get; set; }
    public PaymentPurpose Purpose { get; set; }
    public PaymentMethod Method { get; set; }

    /// <summary>Online only: which payment company.</summary>
    public PaymentGateway? Gateway { get; set; }

    public decimal Amount { get; set; }
    public PaymentStatus Status { get; set; }

    // Cash (FR-PAY-002, FR-PAY-016): the provider records, the customer confirms.
    public decimal? CashRecordedAmount { get; set; }
    public long? CashRecordedByUserId { get; set; }
    public DateTime? CashRecordedAt { get; set; }
    public decimal? CustomerConfirmedAmount { get; set; }
    public DateTime? CustomerConfirmedAt { get; set; }

    /// <summary>Online: set only after the server checked the payment with the payment company (FR-PAY-003).</summary>
    public DateTime? VerifiedAt { get; set; }

    /// <summary>Made by the server for each item, so creating the same item twice is refused by the database.</summary>
    public string IdempotencyKey { get; set; } = "";

    /// <summary><c>RC-10001</c>…, given when the item is paid (FR-PAY-021).</summary>
    public string? ReceiptNumber { get; set; }

    public DateTime? PaidAt { get; set; }

    public byte[] RowVersion { get; set; } = [];
}
