using System.Text.Json.Serialization;

namespace WorkerMarketplace.Application.Catalog.Contracts;

/// <summary>A category as admins see it, with service counts and (for pricing staff) the current commission.</summary>
public sealed record AdminCategory(
    Guid CategoryPublicId,
    string NameEn,
    string? NameNe,
    string? DescriptionEn,
    string? DescriptionNe,
    Guid? IconFileId,
    int SortOrder,
    bool IsActive,
    int ServicesActive,
    int ServicesTotal,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? CommissionPercent,
    string Etag)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? Warnings { get; init; }
}
