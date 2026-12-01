namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>The wards a provider works in (used by sign-up and by settings).</summary>
public sealed record AreasInput(IReadOnlyList<int>? WardIds);
