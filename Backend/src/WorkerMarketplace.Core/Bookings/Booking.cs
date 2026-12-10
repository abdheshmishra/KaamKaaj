using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Bookings;

/// <summary>
/// bkg.Bookings — one job a customer booked with a provider. Prices and the address are copied in when the booking is
/// made, so later catalog or address changes never change it.
/// </summary>
public sealed class Booking : AuditedEntity
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();

    /// <summary>What people quote on the phone, e.g. WM-10001.</summary>
    public string BookingNumber { get; set; } = "";
    public BookingType BookingType { get; set; }
    public long CustomerUserId { get; set; }
    public long ProviderId { get; set; }
    public int ServiceId { get; set; }

    /// <summary>Set for bookings made from a quote or inspection offer (quotations step).</summary>
    public long? JobRequestId { get; set; }
    public long? InspectionOfferId { get; set; }

    /// <summary>A follow-up visit to put right earlier work.</summary>
    public long? ParentBookingId { get; set; }
    public BookingStatus Status { get; set; } = BookingStatus.Requested;

    // ---------- address, copied from the customer's saved address ----------
    public long AddressId { get; set; }
    public int WardId { get; set; }
    public string AddressText { get; set; } = "";
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }

    // ---------- when and what ----------
    public DateTime SlotStart { get; set; }
    public DateTime SlotEnd { get; set; }
    public string? Description { get; set; }
    public decimal? Quantity { get; set; }

    // ---------- prices, copied when the booking is made ----------
    public decimal? UnitPrice { get; set; }
    public decimal? EstimatedTotal { get; set; }
    public decimal? VisitFee { get; set; }
    public decimal? InspectionFee { get; set; }
    public decimal CommissionPercent { get; set; }
    public long? ApprovedQuoteVersionId { get; set; }

    /// <summary>Set when the job is completed.</summary>
    public decimal? FinalAmount { get; set; }
    public PaymentMethod PaymentMethod { get; set; }

    // ---------- timers ----------
    /// <summary>The provider must accept or decline by then, or the request ends by itself.</summary>
    public DateTime? ResponseDueAt { get; set; }

    /// <summary>Company bookings: a member should be assigned by then.</summary>
    public DateTime? AssignDueAt { get; set; }

    /// <summary>
    /// Set when the customer turned down a price and asked for a new one: the provider must send it by then, or the
    /// booking is cancelled.
    /// </summary>
    public DateTime? NewPriceDueAt { get; set; }

    // ---------- milestones ----------
    public DateTime? AcceptedAt { get; set; }
    public DateTime? EnRouteAt { get; set; }
    public DateTime? ArrivedAt { get; set; }
    public DateTime? WorkStartedAt { get; set; }
    public DateTime? WorkSubmittedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public CompletionMethod? CompletionMethod { get; set; }

    // ---------- cancellation ----------
    public DateTime? CancelledAt { get; set; }
    public long? CancelledByUserId { get; set; }
    public string? CancelledByRole { get; set; }
    public int? CancelReasonCodeId { get; set; }
    public string? CancelNote { get; set; }
    public decimal? CancellationFee { get; set; }

    /// <summary>Which cancellation rule was applied, e.g. <c>provider-reject</c>.</summary>
    public string? CancelPolicyCode { get; set; }

    /// <summary>Admin cancellations only: whether the customer caused it.</summary>
    public bool? CancelCustomerCaused { get; set; }

    /// <summary>An open dispute stops payouts and refunds until it is resolved.</summary>
    public bool HasOpenDispute { get; set; }

    public byte[] RowVersion { get; set; } = [];
}
