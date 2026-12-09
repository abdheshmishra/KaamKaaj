using WorkerMarketplace.Core.Bookings;

namespace WorkerMarketplace.Application.Bookings.Contracts;

/// <summary>
/// The answer to every booking action: where the booking is now and what the caller can do next. Apps show only the
/// buttons in <see cref="AllowedActions"/>.
/// </summary>
public sealed record BookingSummary(
    Guid PublicId,
    string BookingNumber,
    BookingType BookingType,
    BookingStatus Status,
    IReadOnlyList<string> AllowedActions,
    DateTime? ResponseDueAtUtc = null,
    DateTime? AssignDueAtUtc = null,
    decimal? EstimatedTotal = null,
    MemberRef? Member = null,
    bool? AssignmentOverdue = null);
