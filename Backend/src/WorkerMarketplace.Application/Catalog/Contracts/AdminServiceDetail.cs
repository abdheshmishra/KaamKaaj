using WorkerMarketplace.Core.Catalog;

namespace WorkerMarketplace.Application.Catalog.Contracts;

/// <summary>Everything about one service, as admins see it.</summary>
public sealed record AdminServiceDetail(
    Guid ServicePublicId,
    Guid CategoryPublicId,
    string NameEn,
    string? NameNe,
    string? DescriptionEn,
    string? DescriptionNe,
    string? WhatsIncludedEn,
    string? WhatsIncludedNe,
    BookingMode BookingMode,
    PriceBasis? PriceBasis,
    string? UnitNameEn,
    string? UnitNameNe,
    decimal? MinHours,
    decimal? MinPrice,
    decimal? MaxPrice,
    decimal? VisitFee,
    decimal? InspectionFee,
    string? FeeDisclosureEn,
    string? FeeDisclosureNe,
    short DefaultDurationMinutes,
    short MaxQuantity,
    bool IsActive,
    IReadOnlyList<string> ActivationBlockedBy,
    int SortOrder,
    string Etag);
