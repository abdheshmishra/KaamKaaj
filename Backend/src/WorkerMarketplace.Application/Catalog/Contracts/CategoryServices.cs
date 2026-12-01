using WorkerMarketplace.Core.Catalog;

namespace WorkerMarketplace.Application.Catalog.Contracts;

/// <summary>A category and its active services.</summary>
public sealed record CategoryServices(CategoryRef Category, IReadOnlyList<ServiceItem> Items);

/// <summary>One service in a category list, named in the requested language.</summary>
public sealed record ServiceItem(
    Guid ServiceId,
    string Name,
    string? Description,
    BookingMode BookingMode,
    PriceBasis? PriceBasis,
    decimal? MinPrice,
    decimal? MaxPrice,
    string? UnitName,
    decimal? MinHours);
