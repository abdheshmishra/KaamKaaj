using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Bookings;

/// <summary>
/// bkg.BookingStatusHistory — one row per status change, kept for ever. Append-only: rows can never be changed or
/// deleted.
/// </summary>
public sealed class BookingStatusChange : CreationAuditedEntity
{
    public long Id { get; set; }
    public long BookingId { get; set; }

    /// <summary>Empty for the first row, when the booking was made.</summary>
    public BookingStatus? FromStatus { get; set; }
    public BookingStatus ToStatus { get; set; }

    /// <summary>The action name, e.g. <c>create</c>, <c>accept</c>, <c>expire</c>.</summary>
    public string Action { get; set; } = "";

    /// <summary>Empty when the system did it (a timer).</summary>
    public long? ActorUserId { get; set; }

    /// <summary>One of <see cref="ActorRoles"/>.</summary>
    public string ActorRole { get; set; } = "";
    public int? ReasonCodeId { get; set; }
    public string? Note { get; set; }
    public DateTime OccurredAt { get; set; }
    public string? CorrelationId { get; set; }
}
