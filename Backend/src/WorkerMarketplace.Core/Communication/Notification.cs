using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Communication;

/// <summary>
/// com.Notifications — one entry in a person's notification list (FR-NOT-001). Written by the outbox worker before
/// anything is sent (FR-NOT-003), with the title and body already in the person's language (FR-NOT-004). The texts
/// are lock-screen safe: a first name and the service at most.
/// </summary>
public sealed class Notification : AuditedEntity
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public long UserId { get; set; }

    /// <summary>Customer or provider side: the app that shows it and receives its push.</summary>
    public NotificationSide Side { get; set; }

    /// <summary>What happened, e.g. <c>booking.accepted</c> (API §10 list).</summary>
    public string Type { get; set; } = "";
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";

    /// <summary>Website path of the screen it is about, e.g. <c>/bookings/{id}</c> or <c>/work/jobs/{id}</c>.</summary>
    public string? DeepLink { get; set; }
    public long? BookingId { get; set; }
    public long? CaseId { get; set; }
    public DateTime? ReadAt { get; set; }

    /// <summary>The event it came from; with <see cref="UserId"/> unique, so a retried event adds no second entry.</summary>
    public long? OutboxMessageId { get; set; }

    /// <summary>When the push step was done (sent, or nothing to send to); null while it still has to be tried.</summary>
    public DateTime? DeliveredAt { get; set; }
}
