using WorkerMarketplace.Core.Catalog;

namespace WorkerMarketplace.Application.Catalog.Contracts;

/// <summary>Everything a customer sees about one service.</summary>
public sealed record ServiceDetail(
    Guid ServiceId,
    string Name,
    CategoryRef Category,
    string? Description,
    string? WhatsIncluded,
    BookingMode BookingMode,
    PriceBasis? PriceBasis,
    decimal? MinPrice,
    decimal? MaxPrice,
    string? UnitName,
    decimal? MinHours,
    short DefaultDurationMinutes,
    short MaxQuantity,
    decimal? VisitFee,
    decimal? InspectionFee,
    string? FeeDisclosure,
    bool IsActive);
