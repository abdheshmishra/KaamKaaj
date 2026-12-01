using WorkerMarketplace.Core.Catalog;

namespace WorkerMarketplace.Application.Catalog.Contracts;

/// <summary>Categories and services whose names match a search.</summary>
public sealed record CatalogSearchResult(
    IReadOnlyList<SearchCategory> Categories,
    IReadOnlyList<SearchService> Services);

/// <summary>A matching category.</summary>
public sealed record SearchCategory(Guid CategoryId, string Name);

/// <summary>A matching service.</summary>
public sealed record SearchService(
    Guid ServiceId,
    string Name,
    string CategoryName,
    BookingMode BookingMode,
    PriceBasis? PriceBasis,
    decimal? MinPrice,
    decimal? MaxPrice);
