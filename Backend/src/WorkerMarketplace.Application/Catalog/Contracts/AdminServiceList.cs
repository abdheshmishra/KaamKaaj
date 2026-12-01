using WorkerMarketplace.Core.Catalog;

namespace WorkerMarketplace.Application.Catalog.Contracts;

/// <summary>Services as admins see them in a list.</summary>
public sealed record AdminServiceList(IReadOnlyList<AdminServiceItem> Items);

/// <summary>One service in the admin list, with what still stops it from being activated.</summary>
public sealed record AdminServiceItem(
    Guid ServicePublicId,
    Guid CategoryPublicId,
    string NameEn,
    string? NameNe,
    BookingMode BookingMode,
    PriceBasis? PriceBasis,
    decimal? MinPrice,
    decimal? MaxPrice,
    decimal? VisitFee,
    bool IsActive,
    IReadOnlyList<string> ActivationBlockedBy,
    int SortOrder,
    string Etag);
