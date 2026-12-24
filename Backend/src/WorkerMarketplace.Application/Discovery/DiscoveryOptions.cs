namespace WorkerMarketplace.Application.Discovery;

/// <summary>Search and booking-time settings, read from the "Discovery" configuration section.</summary>
public sealed class DiscoveryOptions
{
    public const string Section = "Discovery";

    /// <summary>Below this many reviews a provider is shown as "New" and has no average.</summary>
    public int NewProviderReviewThreshold { get; set; } = 3;

    /// <summary>How many of the top 5 search places go to a new provider (when there is one).</summary>
    public int NewProviderSlotsInTop5 { get; set; } = 1;

    /// <summary>How many days ahead (today included) customers can pick a time.</summary>
    public int BookingDaysAhead { get; set; } = 14;

    /// <summary>The longest per-hour job bookable at a fixed price; longer jobs use "Get quotes".</summary>
    public int MaxQuantityHours { get; set; } = 12;

    /// <summary>Minutes a provider has to answer a booking for today.</summary>
    public int SameDayResponseMinutes { get; set; } = 30;

    /// <summary>Minutes a provider has to answer a booking for a later day.</summary>
    public int ScheduledResponseMinutes { get; set; } = 240;

    /// <summary>
    /// Seconds that search and free-time lists may reuse who offers a service in a ward, with their weekly hours and
    /// days off (D-127). Bookings are always read fresh, and booking, accepting and quoting never use this. 0 turns
    /// it off.
    /// </summary>
    [System.ComponentModel.DataAnnotations.Range(0, 300)]
    public int BrowseCacheSeconds { get; set; } = 30;
}
