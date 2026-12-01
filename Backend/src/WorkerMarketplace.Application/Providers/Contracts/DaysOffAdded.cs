namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>The days off just added, and how many accepted bookings fall on them.</summary>
public sealed record DaysOffAdded(IReadOnlyList<DayOffItem> Items, int OverlappingBookingCount);
