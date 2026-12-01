namespace WorkerMarketplace.Core.Common;

/// <summary>Base for ordinary tables: all four standard columns.</summary>
public abstract class AuditedEntity : IAudited
{
    public DateTime CreatedAt { get; set; }
    public long? CreatedByUserId { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedByUserId { get; set; }
}
