using WorkerMarketplace.Application.Files.Contracts;

namespace WorkerMarketplace.Application.Catalog.Contracts;

/// <summary>Active categories in display order.</summary>
public sealed record CategoryList(IReadOnlyList<CategoryItem> Items);

/// <summary>One category, named in the requested language.</summary>
public sealed record CategoryItem(
    Guid CategoryId,
    string Name,
    string NameEn,
    string? Description,
    FileLink? Icon,
    int SortOrder);
