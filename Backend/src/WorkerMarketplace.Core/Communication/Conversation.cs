using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Communication;

/// <summary>
/// com.Conversations — the one chat of a booking (FR-COMM-001). Made with the booking's first message. Who may read
/// and write, and whether it is open, follow from the booking itself (D-100): its parties, its status and when it was
/// completed or cancelled.
/// </summary>
public sealed class Conversation : CreationAuditedEntity
{
    public long Id { get; set; }
    public long BookingId { get; set; }
}
