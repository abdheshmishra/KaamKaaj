namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>The weekly hours step.</summary>
public sealed record AvailabilityInput(IReadOnlyList<DayInput>? Weekly);
