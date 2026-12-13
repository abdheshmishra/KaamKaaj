using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Trust;

/// <summary>
/// trs.CaseMessages — a message or one evidence photo on a case. Append-only: rows can never be changed or deleted,
/// so the evidence stays as it was sent.
/// </summary>
public sealed class CaseMessage : CreationAuditedEntity
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public long CaseId { get; set; }

    /// <summary>Empty when the system wrote it.</summary>
    public long? AuthorUserId { get; set; }
    public CaseMessageVisibility Visibility { get; set; }
    public string? Body { get; set; }
    public long? FileId { get; set; }
}
