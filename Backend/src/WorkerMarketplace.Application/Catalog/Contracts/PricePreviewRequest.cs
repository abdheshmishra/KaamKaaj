namespace WorkerMarketplace.Application.Catalog;

/// <summary>Body for previewing a new price range.</summary>
public sealed record PricePreviewRequest(decimal? MinPrice, decimal? MaxPrice);
