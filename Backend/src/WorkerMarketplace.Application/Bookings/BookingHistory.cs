using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Communication;
using WorkerMarketplace.Core.Bookings;

namespace WorkerMarketplace.Application.Bookings;

/// <summary>
/// Records a status change: the history row and the "tell people" outbox message. The caller saves them in the same
/// transaction as the booking itself.
/// </summary>
public sealed class BookingHistory(IAppDbContext db, OutboxWriter outbox, IRequestContext request)
{
    /// <param name="booking">The booking, already moved to its new status.</param>
    /// <param name="fromStatus">Null when the booking has just been made.</param>
    /// <param name="action">One of <see cref="BookingActions"/>.</param>
    /// <param name="actorUserId">Null when the system did it.</param>
    /// <param name="actorRole">One of <see cref="ActorRoles"/>.</param>
    /// <param name="occurredAtUtc">When it happened.</param>
    /// <param name="reasonCodeId">The reason chosen, if any.</param>
    /// <param name="note">The text typed with an "other" reason.</param>
    /// <param name="repeatKey">
    /// For actions that can happen more than once on a booking (prices and their versions): what makes this one
    /// different, so its message isn't mistaken for a repeat of the last.
    /// </param>
    /// <param name="memberUserId">Assign / reassign: the member who now has the job (for their notification).</param>
    /// <param name="previousMemberUserId">Reassign: the member who no longer has it.</param>
    public void Record(Booking booking, BookingStatus? fromStatus, string action, long? actorUserId, string actorRole,
        DateTime occurredAtUtc, int? reasonCodeId = null, string? note = null, string? repeatKey = null,
        long? memberUserId = null, long? previousMemberUserId = null)
    {
        ArgumentNullException.ThrowIfNull(booking);
        db.Set<BookingStatusChange>().Add(new BookingStatusChange
        {
            BookingId = booking.Id,
            FromStatus = fromStatus,
            ToStatus = booking.Status,
            Action = action,
            ActorUserId = actorUserId,
            ActorRole = actorRole,
            ReasonCodeId = reasonCodeId,
            Note = note,
            OccurredAt = occurredAtUtc,
            CorrelationId = request.CorrelationId,
        });

        // booking.requested, booking.accepted, booking.rejected, booking.expired, ...
        var messageType = "booking." + EventNameFor(action);
        var previousStatus = fromStatus?.ToString();
        object payload = memberUserId is null
            ? new { bookingId = booking.PublicId, booking.BookingNumber, status = booking.Status.ToString(), previousStatus, action }
            : new
            {
                bookingId = booking.PublicId, booking.BookingNumber, status = booking.Status.ToString(), previousStatus,
                action, memberUserId, previousMemberUserId,
            };
        outbox.Add(messageType, payload,
            messageType + ":" + booking.PublicId + (repeatKey is null ? "" : ":" + repeatKey));
    }

    /// <summary>
    /// The event name from the API list (§10). Price and problem-report steps keep their action name: their own
    /// events (quote.*, booking.disputed) carry the notification, these only mark the status change.
    /// </summary>
    internal static string EventNameFor(string action) => action switch
    {
        BookingActions.Create => "requested",
        BookingActions.Accept => "accepted",
        BookingActions.Reject => "rejected",
        BookingActions.Expire => "expired",
        BookingActions.Cancel => "cancelled",
        BookingActions.StartTravel => "en-route",
        BookingActions.VerifyArrival => "arrived",
        BookingActions.StartWork => "in-progress",
        BookingActions.SubmitWork => "work-submitted",
        BookingActions.VerifyCompletion or BookingActions.ConfirmCompletion or BookingActions.CompleteManual => "completed",
        BookingActions.Assign or BookingActions.Reassign => "member-assigned",
        BookingActions.StartInspection => "inspecting",
        BookingActions.NoNewPrice or BookingActions.CancelUnassigned => "cancelled",
        _ => action,
    };
}
