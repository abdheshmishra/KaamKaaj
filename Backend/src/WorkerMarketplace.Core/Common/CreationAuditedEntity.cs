namespace WorkerMarketplace.Core.Common;

/// <summary>Base for append-only tables: created columns only; the database rejects changes.</summary>
public abstract class CreationAuditedEntity : ICreationAudited
{
    public DateTime CreatedAt { get; set; }
    public long? CreatedByUserId { get; set; }
}
