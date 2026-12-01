namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>One day off.</summary>
public sealed record DayOffItem(Guid DayOffId, DateOnly LocalDate, string? Note);
