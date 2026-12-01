namespace WorkerMarketplace.Application.Discovery;

/// <summary>A bookable time window, in UTC.</summary>
public readonly record struct TimeSlot(DateTime StartUtc, DateTime EndUtc);
