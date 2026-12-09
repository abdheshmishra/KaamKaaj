namespace WorkerMarketplace.Core.Bookings;

/// <summary>Where a booking is. Only booking actions change it; apps never send a status.</summary>
public enum BookingStatus
{
    Requested,
    Assigned,
    Accepted,
    WorkerEnRoute,
    Arrived,
    Inspection,
    QuotationPending,
    QuotationApproved,
    InProgress,
    WorkSubmitted,
    Completed,
    Disputed,
    Cancelled,
    Refunded,
}
