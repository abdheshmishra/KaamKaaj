using WorkerMarketplace.Application.Common;

namespace WorkerMarketplace.Application.Catalog.Contracts;

/// <summary>
/// Body for changing a service's price range and fees. <c>ExpectedAffectedProviderCount</c> is the number the preview
/// showed, so the change is refused if it has changed since.
/// </summary>
public sealed record PricingUpdateRequest(
    decimal? MinPrice,
    decimal? MaxPrice,
    decimal? VisitFee,
    decimal? InspectionFee,
    string? FeeDisclosureEn,
    string? FeeDisclosureNe,
    int? ExpectedAffectedProviderCount,
    ReasonBlock? Reason);
