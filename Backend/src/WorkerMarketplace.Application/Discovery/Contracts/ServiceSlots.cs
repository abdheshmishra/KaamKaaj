namespace WorkerMarketplace.Application.Discovery.Contracts;

/// <summary>
/// The bookable start times for a service in a ward on one day, and whether any provider is free for each.
/// The apps never work out slots themselves.
/// </summary>
public sealed record ServiceSlots(
    Guid ServiceId,
    int WardId,
    DateOnly Date,
    string TimeZone,
    ResponseWindows ResponseWindows,
    int SlotMinutes,
    IReadOnlyList<SlotItem> Slots);

/// <summary>How long a provider has to answer a booking request.</summary>
public sealed record ResponseWindows(int SameDayMinutes, int ScheduledMinutes);

public sealed record SlotItem(DateTime SlotStartUtc, DateTime SlotEndUtc, string LocalStart, bool HasAvailableProvider);
