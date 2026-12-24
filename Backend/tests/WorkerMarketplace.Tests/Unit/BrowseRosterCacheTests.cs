using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Discovery;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Tests.Identity;

namespace WorkerMarketplace.Tests.Unit;

/// <summary>The few-seconds reuse of who offers a service in a ward, for search and free times only (D-127).</summary>
public sealed class BrowseRosterCacheTests
{
    private static readonly DateOnly Today = new(2026, 12, 24);
    private readonly MutableClock _clock = new(new DateTimeOffset(2026, 12, 24, 6, 0, 0, TimeSpan.Zero));

    private BrowseRosterCache Cache(int seconds) =>
        new(_clock, Options.Create(new DiscoveryOptions { BrowseCacheSeconds = seconds }));

    private static ProviderRoster Roster(DateOnly from, DateOnly to) => new(
        [],
        Array.Empty<AvailabilityRule>().ToLookup(r => (r.ProviderId, r.MemberUserId)),
        Array.Empty<DateOnly>().ToLookup(_ => (0L, (long?)null)),
        Array.Empty<long>().ToLookup(_ => 0L),
        from,
        to);

    [Fact]
    public void A_roster_is_reused_until_its_time_is_up_then_read_again()
    {
        var cache = Cache(30);
        var roster = Roster(Today, Today.AddDays(31));
        cache.Keep(5, 7, roster);

        _clock.Advance(TimeSpan.FromSeconds(29));
        Assert.Same(roster, cache.Find(5, 7, Today, Today.AddDays(13)));

        _clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Null(cache.Find(5, 7, Today, Today.AddDays(13)));
    }

    [Fact]
    public void Another_service_or_ward_or_days_outside_the_loaded_days_off_are_not_served()
    {
        var cache = Cache(30);
        cache.Keep(5, 7, Roster(Today, Today.AddDays(31)));

        Assert.Null(cache.Find(6, 7, Today, Today));
        Assert.Null(cache.Find(5, 8, Today, Today));
        Assert.Null(cache.Find(5, 7, Today.AddDays(-1), Today));
        Assert.Null(cache.Find(5, 7, Today, Today.AddDays(32)));
    }

    [Fact]
    public void Zero_seconds_turns_it_off()
    {
        var cache = Cache(0);
        cache.Keep(5, 7, Roster(Today, Today.AddDays(31)));

        Assert.Null(cache.Find(5, 7, Today, Today));
    }

    [Fact]
    public void A_clock_set_back_does_not_keep_an_old_roster_alive()
    {
        var cache = Cache(30);
        cache.Keep(5, 7, Roster(Today, Today.AddDays(31)));

        _clock.Advance(TimeSpan.FromMinutes(-5));
        Assert.Null(cache.Find(5, 7, Today, Today));
    }
}
