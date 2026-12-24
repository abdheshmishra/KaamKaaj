using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Operations;

namespace WorkerMarketplace.Application.Operations.Settings;

/// <summary>
/// The saved settings, read from <c>ops.SystemSettings</c> and kept for a minute (so several servers converge);
/// a save on this server refreshes it at once. Version changes whenever the values may have changed.
/// </summary>
public sealed class SettingsCache(IServiceScopeFactory scopes, IClock clock)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(1);
    private readonly Lock _gate = new();
    private Snapshot? _current;

    public sealed record Snapshot(long Version, IReadOnlyDictionary<string, string> Values, DateTimeOffset LoadedAt);

    public Snapshot Current()
    {
        var now = clock.UtcNow;
        var current = _current;
        if (current is not null && now - current.LoadedAt < Lifetime && now >= current.LoadedAt)
        {
            return current;
        }

        lock (_gate)
        {
            if (_current is { } again && now - again.LoadedAt < Lifetime && now >= again.LoadedAt)
            {
                return again;
            }

            Dictionary<string, string> values;
            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
                values = db.Set<SystemSetting>().AsNoTracking().ToDictionary(s => s.Key, s => s.Value, StringComparer.Ordinal);
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                // The database is not reachable: keep what we had (or the configured defaults) and try again in 10 s.
                var kept = _current ?? new Snapshot(0, new Dictionary<string, string>(), now);
                _current = kept with { LoadedAt = now - Lifetime + TimeSpan.FromSeconds(10) };
                return _current;
            }

            var version = (_current?.Version ?? 0) + 1;
            if (_current is not null && Same(_current.Values, values))
            {
                version = _current.Version;
            }

            _current = new Snapshot(version, values, now);
            return _current;
        }
    }

    /// <summary>Forget the values so the next read loads them again (after a save).</summary>
    public void Refresh()
    {
        lock (_gate)
        {
            if (_current is not null)
            {
                _current = _current with { LoadedAt = DateTimeOffset.MinValue };
            }
        }
    }

    private static bool Same(IReadOnlyDictionary<string, string> a, Dictionary<string, string> b) =>
        a.Count == b.Count && a.All(pair => b.TryGetValue(pair.Key, out var value) && value == pair.Value);
}
