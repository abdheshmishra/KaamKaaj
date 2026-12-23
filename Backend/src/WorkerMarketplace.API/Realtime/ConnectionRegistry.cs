using System.Collections.Concurrent;

namespace WorkerMarketplace.API.Realtime;

/// <summary>
/// Who is connected and which bookings each connection follows — the <c>user:{id}</c> and <c>booking:{id}</c> groups of
/// API §13. Kept here rather than in SignalR groups so an event meant for both a booking's watchers and named people
/// reaches each connection once, and so a person can be taken off a booking when the job moves to someone else. In
/// memory: right for one API server; a second server needs a shared store (KI-035).
/// </summary>
internal sealed class ConnectionRegistry
{
    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<string, byte>> _byUser = new();
    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<string, byte>> _byBooking = new();
    private readonly ConcurrentDictionary<string, Guid> _userOf = new();

    public void Connect(Guid userPublicId, string connectionId)
    {
        _userOf[connectionId] = userPublicId;
        Set(_byUser, userPublicId)[connectionId] = 0;
    }

    public void Disconnect(string connectionId)
    {
        if (_userOf.TryRemove(connectionId, out var user) && _byUser.TryGetValue(user, out var connections))
        {
            connections.TryRemove(connectionId, out _);
        }

        foreach (var watchers in _byBooking.Values)
        {
            watchers.TryRemove(connectionId, out _);
        }
    }

    public void Watch(Guid bookingPublicId, string connectionId)
    {
        if (_userOf.ContainsKey(connectionId))
        {
            Set(_byBooking, bookingPublicId)[connectionId] = 0;
        }
    }

    public void StopWatching(Guid bookingPublicId, string connectionId)
    {
        if (_byBooking.TryGetValue(bookingPublicId, out var watchers))
        {
            watchers.TryRemove(connectionId, out _);
        }
    }

    /// <summary>Takes all of this person's connections off the booking.</summary>
    public void StopWatching(Guid bookingPublicId, Guid userPublicId)
    {
        foreach (var connectionId in Of(_byUser, userPublicId))
        {
            StopWatching(bookingPublicId, connectionId);
        }
    }

    /// <summary>Every connection of these people and (optionally) every watcher of the booking, each once.</summary>
    public IReadOnlyList<string> Recipients(IEnumerable<Guid> userPublicIds, Guid? bookingPublicId)
    {
        var all = new HashSet<string>(StringComparer.Ordinal);
        foreach (var user in userPublicIds)
        {
            all.UnionWith(Of(_byUser, user));
        }

        if (bookingPublicId is { } booking)
        {
            all.UnionWith(Of(_byBooking, booking));
        }

        return all.ToList();
    }

    private static ConcurrentDictionary<string, byte> Set(
        ConcurrentDictionary<Guid, ConcurrentDictionary<string, byte>> map, Guid key) =>
        map.GetOrAdd(key, _ => new ConcurrentDictionary<string, byte>(StringComparer.Ordinal));

    private static ICollection<string> Of(ConcurrentDictionary<Guid, ConcurrentDictionary<string, byte>> map, Guid key) =>
        map.TryGetValue(key, out var set) ? set.Keys : [];
}
