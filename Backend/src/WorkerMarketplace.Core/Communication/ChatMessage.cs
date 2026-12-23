using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Communication;

/// <summary>
/// com.Messages — one chat message: some text, one photo, or both (UX-36). Never changed or deleted by anyone
/// (FR-COMM-003, append-only trigger) except the report columns, so a reported message stays as it was sent.
/// </summary>
public sealed class ChatMessage : CreationAuditedEntity
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public long ConversationId { get; set; }
    public long SenderUserId { get; set; }
    public string? Body { get; set; }
    public long? FileId { get; set; }

    /// <summary>Made by the sender's app; the same id twice is one message, so a retried send can't duplicate.</summary>
    public Guid ClientMessageId { get; set; }

    public DateTime? ReportedAt { get; set; }
    public long? ReportedByUserId { get; set; }
    public int? ReportReasonCodeId { get; set; }
    public string? ReportNote { get; set; }
}
