namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>Days off in the requested date range.</summary>
public sealed record DaysOffList(IReadOnlyList<DayOffItem> Items);
