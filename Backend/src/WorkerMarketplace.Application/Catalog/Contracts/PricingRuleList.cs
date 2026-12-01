using WorkerMarketplace.Core.Catalog;

namespace WorkerMarketplace.Application.Catalog.Contracts;

/// <summary>Price ranges and fees of every service, for pricing staff.</summary>
public sealed record PricingRuleList(IReadOnlyList<PricingRule> Items, string FeeAmountsNote);

/// <summary>The price range and fees of one service, and how many provider rates it affects.</summary>
public sealed record PricingRule(
    Guid ServicePublicId,
    string Service,
    string Category,
    BookingMode BookingMode,
    PriceBasis? PriceBasis,
    decimal? MinPrice,
    decimal? MaxPrice,
    decimal? VisitFee,
    decimal? InspectionFee,
    string? FeeDisclosureEn,
    string? FeeDisclosureNe,
    int ProvidersWithRates,
    int InactiveRates,
    ChangedBy? LastChanged,
    string Etag);

/// <summary>Who last changed something, and when.</summary>
public sealed record ChangedBy(string? By, DateTime AtUtc);
