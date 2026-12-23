using WorkerMarketplace.Core.Bookings;

namespace WorkerMarketplace.Application.Chat;

/// <summary>
/// Whether a booking's chat is open (API §9.0, D-026, D-100). Worked out from the booking every time, so it can't
/// drift from the booking's real state: closed until the provider accepts, read-only straight away after a
/// cancellation, and read-only once the completion is <see cref="DaysAfterCompletion"/> days old. A dispute keeps it open.
/// </summary>
public static class ChatRules
{
    public const int DaysAfterCompletion = 7;
    public const string NotOpen = "NotOpen";
    public const string Open = "Open";
    public const string ReadOnly = "ReadOnly";

    public static string StateOf(Booking booking, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(booking);
        if (booking.Status is BookingStatus.Cancelled or BookingStatus.Refunded)
        {
            return ReadOnly;
        }

        if (booking.Status == BookingStatus.Requested && booking.AcceptedAt is null)
        {
            return NotOpen;
        }

        return ReadOnlyFrom(booking) is { } from && now >= from ? ReadOnly : Open;
    }

    /// <summary>When writing stops: the cancellation, or completion + 7 days; null while neither applies.</summary>
    public static DateTime? ReadOnlyFrom(Booking booking)
    {
        ArgumentNullException.ThrowIfNull(booking);
        if (booking.Status is BookingStatus.Cancelled or BookingStatus.Refunded)
        {
            return booking.CancelledAt ?? booking.CompletedAt ?? booking.UpdatedAt ?? booking.CreatedAt;
        }

        return booking.CompletedAt?.AddDays(DaysAfterCompletion);
    }
}
