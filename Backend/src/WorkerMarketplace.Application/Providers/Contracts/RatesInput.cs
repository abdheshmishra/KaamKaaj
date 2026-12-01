namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>Rates for fixed-price services (used by sign-up and by settings).</summary>
public sealed record RatesInput(IReadOnlyList<RateInput>? Rates);

public sealed record RateInput(Guid? ServiceId, decimal? Rate);
