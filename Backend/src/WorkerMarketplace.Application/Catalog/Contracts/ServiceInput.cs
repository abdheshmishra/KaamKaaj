using WorkerMarketplace.Core.Catalog;

namespace WorkerMarketplace.Application.Catalog.Contracts;

/// <summary>Body for creating or editing a service.</summary>
public sealed record ServiceInput(
    Guid? CategoryId,
    string? NameEn,
    string? NameNe,
    string? DescriptionEn,
    string? DescriptionNe,
    string? WhatsIncludedEn,
    string? WhatsIncludedNe,
    BookingMode? BookingMode,
    PriceBasis? PriceBasis,
    string? UnitNameEn,
    string? UnitNameNe,
    decimal? MinHours);
