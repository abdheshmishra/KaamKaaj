namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>The working periods of one day of the week (0 = Sunday ... 6 = Saturday).</summary>
public sealed record DayView(int DayOfWeek, IReadOnlyList<RangeView> Ranges);

/// <summary>One working period, as local "HH:mm" times.</summary>
public sealed record RangeView(string Start, string End);
