using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;

namespace WorkerMarketplace.Application.Discovery;

/// <summary>
/// Who offers a service in a ward, with their weekly hours and days off, kept for a few seconds
/// (<see cref="DiscoveryOptions.BrowseCacheSeconds"/>) so that many customers looking at the same service and ward
/// don't make the database read the same rows again and again (step 11.4, D-127). Only for looking around: a booking
/// request, an accept or a quote always reads everything fresh, so an out-of-date entry can never let a wrong booking
/// through. Bookings themselves are never kept here.
/// </summary>
public sealed class BrowseRosterCache(IClock clock, IOptions<DiscoveryOptions> options)
{
    private readonly ConcurrentDictionary<(int ServiceId, int WardId), Entry> _entries = new();

    private sealed record Entry(ProviderRoster Roster, DateTimeOffset LoadedAt);

    internal TimeSpan Lifetime => TimeSpan.FromSeconds(options.Value.BrowseCacheSeconds);

    /// <summary>The kept roster when it is fresh enough and covers the days asked for; otherwise null.</summary>
    internal ProviderRoster? Find(int serviceId, int wardId, DateOnly fromDate, DateOnly toDate)
    {
        if (Lifetime <= TimeSpan.Zero || !_entries.TryGetValue((serviceId, wardId), out var entry))
        {
            return null;
        }

        var age = clock.UtcNow - entry.LoadedAt;
        if (age < TimeSpan.Zero || age >= Lifetime)
        {
            _entries.TryRemove(new KeyValuePair<(int, int), Entry>((serviceId, wardId), entry));
            return null;
        }

        return entry.Roster.DaysOffFrom <= fromDate && toDate <= entry.Roster.DaysOffTo ? entry.Roster : null;
    }

    internal void Keep(int serviceId, int wardId, ProviderRoster roster)
    {
        if (Lifetime > TimeSpan.Zero)
        {
            _entries[(serviceId, wardId)] = new Entry(roster, clock.UtcNow);
        }
    }
}
