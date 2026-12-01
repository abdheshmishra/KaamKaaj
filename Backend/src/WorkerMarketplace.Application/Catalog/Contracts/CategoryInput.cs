namespace WorkerMarketplace.Application.Catalog;

/// <summary>Body for creating or editing a service category.</summary>
public sealed record CategoryInput(
    string? NameEn,
    string? NameNe,
    string? DescriptionEn,
    string? DescriptionNe,
    Guid? IconUploadId);
