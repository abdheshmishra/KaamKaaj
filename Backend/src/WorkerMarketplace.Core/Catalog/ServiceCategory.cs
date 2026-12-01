using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Catalog;

/// <summary>cat.ServiceCategories — e.g. Plumbing. Every change is kept in a history table.</summary>
public sealed class ServiceCategory : AuditedEntity
{
    public int Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public string NameEn { get; set; } = "";
    public string? NameNe { get; set; }
    public string? DescriptionEn { get; set; }
    public string? DescriptionNe { get; set; }
    public long? IconFileId { get; set; }
    public int SortOrder { get; set; }

    /// <summary>Only active categories appear to customers. Activation needs a Nepali name.</summary>
    public bool IsActive { get; set; }

    public byte[] RowVersion { get; set; } = [];
}
