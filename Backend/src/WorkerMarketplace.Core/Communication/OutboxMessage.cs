using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Communication;

/// <summary>
/// com.OutboxMessages — something that happened and must be told to people (push, SMS, live update). Written in the
/// same transaction as the change itself, so nothing is announced that did not happen and nothing is lost. A sender
/// picks the rows up later.
/// </summary>
public sealed class OutboxMessage : AuditedEntity
{
    public long Id { get; set; }

    /// <summary>What happened, e.g. <c>booking.requested</c>.</summary>
    public string MessageType { get; set; } = "";
    public string PayloadJson { get; set; } = "{}";

    /// <summary>Empty for an event that the sender turns into messages itself.</summary>
    public OutboxChannel? Channel { get; set; }

    /// <summary>Unique, so a retried request can never add the same message twice.</summary>
    public string IdempotencyKey { get; set; } = "";
    public OutboxStatus Status { get; set; } = OutboxStatus.Pending;
    public byte Attempts { get; set; }
    public DateTime NextAttemptAt { get; set; }
    public string? LastError { get; set; }
    public DateTime? ProcessedAt { get; set; }
}
