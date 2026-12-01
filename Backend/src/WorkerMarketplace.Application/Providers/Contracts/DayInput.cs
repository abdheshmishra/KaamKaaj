namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>One day of weekly hours as sent by the client.</summary>
public sealed record DayInput(int? DayOfWeek, IReadOnlyList<RangeInput>? Ranges);

/// <summary>One working period as sent by the client ("HH:mm").</summary>
public sealed record RangeInput(string? Start, string? End);
