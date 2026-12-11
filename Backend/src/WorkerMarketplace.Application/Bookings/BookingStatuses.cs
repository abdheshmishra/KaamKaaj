using WorkerMarketplace.Core.Bookings;

namespace WorkerMarketplace.Application.Bookings;

/// <summary>Named groups of booking statuses used by lists, clash checks and privacy rules.</summary>
public static class BookingStatuses
{
    /// <summary>Bookings still going on (the customer's "upcoming" list).</summary>
    public static readonly IReadOnlyList<BookingStatus> Active =
    [
        BookingStatus.Requested, BookingStatus.Assigned, BookingStatus.Accepted, BookingStatus.WorkerEnRoute,
        BookingStatus.Arrived, BookingStatus.Inspection, BookingStatus.QuotationPending,
        BookingStatus.QuotationApproved, BookingStatus.InProgress, BookingStatus.WorkSubmitted,
        BookingStatus.Disputed,
    ];

    /// <summary>The customer's "past" list.</summary>
    public static readonly IReadOnlyList<BookingStatus> Finished = [BookingStatus.Completed, BookingStatus.Refunded];

    /// <summary>Statuses a booking can be cancelled from: everything before the work starts.</summary>
    public static readonly IReadOnlyList<BookingStatus> Cancellable =
    [
        BookingStatus.Requested, BookingStatus.Assigned, BookingStatus.Accepted, BookingStatus.WorkerEnRoute,
        BookingStatus.Arrived, BookingStatus.Inspection, BookingStatus.QuotationPending,
        BookingStatus.QuotationApproved,
    ];

    /// <summary>The provider's "past" list.</summary>
    public static readonly IReadOnlyList<BookingStatus> ProviderPast =
        [BookingStatus.Completed, BookingStatus.Cancelled, BookingStatus.Disputed, BookingStatus.Refunded];

    /// <summary>
    /// Accepted work that holds the provider's time. An individual can't be booked twice into one of these slots.
    /// </summary>
    public static readonly IReadOnlyList<BookingStatus> HoldingTime =
    [
        BookingStatus.Assigned, BookingStatus.Accepted, BookingStatus.WorkerEnRoute, BookingStatus.Arrived,
        BookingStatus.Inspection, BookingStatus.QuotationPending, BookingStatus.QuotationApproved,
        BookingStatus.InProgress, BookingStatus.WorkSubmitted,
    ];

    /// <summary>While the job is under way both sides can see each other's phone number.</summary>
    public static bool ShowsPhones(BookingStatus status) =>
        status is not (BookingStatus.Requested or BookingStatus.Completed or BookingStatus.Cancelled
            or BookingStatus.Refunded or BookingStatus.Disputed);
}
