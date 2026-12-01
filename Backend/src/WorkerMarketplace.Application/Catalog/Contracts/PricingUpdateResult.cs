namespace WorkerMarketplace.Application.Catalog.Contracts;

/// <summary>Answer to a price change: the new range and how many provider rates stopped being bookable.</summary>
public sealed record PricingUpdateResult(
    Guid ServicePublicId,
    decimal? MinPrice,
    decimal? MaxPrice,
    int RatesMadeInactive,
    string Etag);
