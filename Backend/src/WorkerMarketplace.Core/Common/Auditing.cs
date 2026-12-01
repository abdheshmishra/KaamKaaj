namespace WorkerMarketplace.Core.Common;

/// <summary>
/// Rows that record who created them and when (append-only tables have only these).
/// Filled automatically when saved (SCHEMA_TABLES "standard columns").
/// </summary>
public interface ICreationAudited
{
    DateTime CreatedAtUtc { get; set; }
    long? CreatedByUserId { get; set; }
}

/// <summary>Rows that also record who last changed them and when.</summary>
public interface IAudited : ICreationAudited
{
    DateTime? UpdatedAtUtc { get; set; }
    long? UpdatedByUserId { get; set; }
}

/// <summary>Base for ordinary tables: all four standard columns.</summary>
public abstract class AuditedEntity : IAudited
{
    public DateTime CreatedAtUtc { get; set; }
    public long? CreatedByUserId { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
    public long? UpdatedByUserId { get; set; }
}

/// <summary>Base for append-only tables: created columns only; the database rejects changes.</summary>
public abstract class CreationAuditedEntity : ICreationAudited
{
    public DateTime CreatedAtUtc { get; set; }
    public long? CreatedByUserId { get; set; }
}
