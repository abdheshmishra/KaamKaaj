using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

/// <summary>
/// Writes a provider's offered services, service areas and weekly hours. Rows that are no longer wanted are hidden
/// (IsActive = false), never deleted, so history is kept and a row comes back if the value is chosen again.
/// </summary>
internal static class ProviderSetupWriter
{
    /// <summary>Makes exactly these services active. A removed service keeps its old rate, inactive.</summary>
    public static async Task ReplaceServicesAsync(IAppDbContext db, long providerId, IReadOnlyList<int> serviceIds,
        CancellationToken ct)
    {
        var rows = await db.Set<ProviderService>()
            .Where(s => s.ProviderId == providerId)
            .ToListAsync(ct).ConfigureAwait(false);
        foreach (var row in rows)
        {
            row.IsActive = serviceIds.Contains(row.ServiceId);
        }

        foreach (var serviceId in serviceIds.Where(id => rows.All(r => r.ServiceId != id)))
        {
            db.Set<ProviderService>().Add(new ProviderService
            {
                ProviderId = providerId,
                ServiceId = serviceId,
                IsActive = true,
            });
        }
    }

    public static Task<List<ProviderServiceArea>> LoadAreasAsync(IAppDbContext db, long providerId,
        CancellationToken ct) =>
        db.Set<ProviderServiceArea>().Where(a => a.ProviderId == providerId).ToListAsync(ct);

    /// <summary>Makes exactly these wards active, given the provider's current area rows.</summary>
    public static void ReplaceAreas(IAppDbContext db, long providerId, List<ProviderServiceArea> current,
        IReadOnlyCollection<int> wardIds)
    {
        foreach (var row in current)
        {
            row.IsActive = wardIds.Contains(row.WardId);
        }

        foreach (var wardId in wardIds.Where(id => current.All(c => c.WardId != id)))
        {
            db.Set<ProviderServiceArea>().Add(new ProviderServiceArea { ProviderId = providerId, WardId = wardId });
        }
    }

    /// <summary>
    /// Replaces the weekly hours of the provider (memberUserId null) or of one company member. The old hours are
    /// hidden and saved together with the new ones.
    /// </summary>
    public static async Task ReplaceWeeklyHoursAsync(IAppDbContext db, long providerId, long? memberUserId,
        IEnumerable<(byte Day, TimeOnly Start, TimeOnly End)> ranges, CancellationToken ct)
    {
        var current = await db.Set<AvailabilityRule>()
            .Where(r => r.ProviderId == providerId && r.MemberUserId == memberUserId && r.IsActive)
            .ToListAsync(ct).ConfigureAwait(false);
        foreach (var rule in current)
        {
            rule.IsActive = false;
        }

        db.Set<AvailabilityRule>().AddRange(ranges.Select(range => new AvailabilityRule
        {
            ProviderId = providerId,
            MemberUserId = memberUserId,
            DayOfWeek = range.Day,
            StartTime = range.Start,
            EndTime = range.End,
        }));
    }
}
