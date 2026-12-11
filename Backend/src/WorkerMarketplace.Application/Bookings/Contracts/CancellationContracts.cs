using WorkerMarketplace.Core.Bookings;

namespace WorkerMarketplace.Application.Bookings.Contracts;

/// <summary>
/// GET /bookings/{id}/cancel-preview: what cancelling would cost and which reasons to offer. Shown before the
/// cancel button is pressed; the fee is checked again when the cancel is sent.
/// </summary>
public sealed record CancelPreview(
    bool Cancellable,
    decimal Fee,
    bool FeeApplies,
    string? PolicyCode,
    string? FeeReasonText,
    DateTime? TravelStartedAtUtc,
    string? ReasonList,
    IReadOnlyList<CancelReasonOption> Reasons,
    string? ConsequenceText = null);

public sealed record CancelReasonOption(string Code, string Label, bool RequiresText, string List);

/// <summary>
/// POST /bookings/{id}/cancel. The customer sends the fee they were shown (<c>expectedFee</c>); a provider never
/// sends one.
/// </summary>
public sealed record CancelBookingRequest(string? ReasonCode, string? Note, decimal? ExpectedFee);

public sealed record CancelledBooking(
    Guid PublicId,
    string BookingNumber,
    BookingType BookingType,
    BookingStatus Status,
    decimal CancellationFee,
    string? FeeStatus,
    IReadOnlyList<string> AllowedActions);
