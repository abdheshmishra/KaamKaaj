namespace WorkerMarketplace.Application.Catalog.Contracts;

/// <summary>Which providers' rates a new price range would put outside the range.</summary>
public sealed record PricePreview(
    int AffectedProviderCount,
    IReadOnlyList<AffectedProvider> AffectedProviders,
    bool ExistingBookingsKeepPrice);

/// <summary>A provider whose current rate falls outside the proposed range.</summary>
public sealed record AffectedProvider(Guid ProviderPublicId, string DisplayName, decimal Rate);
