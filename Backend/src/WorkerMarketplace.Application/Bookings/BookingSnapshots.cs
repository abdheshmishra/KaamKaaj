using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Discovery;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Customers;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Bookings;

/// <summary>
/// The facts copied onto a new booking, whichever way it was made (booked directly or chosen from quotes): the
/// address text, the commission in force, and the deadlines to answer and to pick a team member.
/// </summary>
public sealed class BookingSnapshots(
    IAppDbContext db,
    IClock clock,
    IOptions<DiscoveryOptions> discoveryOptions,
    IOptions<BookingOptions> bookingOptions)
{
    /// <summary>
    /// How long the provider has to answer: shorter for a job today. The answer is always due before the job would
    /// start, whichever comes first.
    /// </summary>
    public (int WindowMinutes, DateTime DueAtUtc) ResponseWindow(TimeSlot slot)
    {
        var now = clock.UtcNow.UtcDateTime;
        var sameDay = SlotGrid.NepalDateOf(slot.StartUtc) == SlotGrid.NepalDateOf(now);
        var windowMinutes = sameDay
            ? discoveryOptions.Value.SameDayResponseMinutes
            : discoveryOptions.Value.ScheduledResponseMinutes;
        var due = now.AddMinutes(windowMinutes);
        return (windowMinutes, due > slot.StartUtc ? slot.StartUtc : due);
    }

    /// <summary>Company jobs: when a team member should be picked by.</summary>
    public DateTime? AssignDueAt(ProviderType providerType, DateTime slotStartUtc) =>
        providerType == ProviderType.Company
            ? slotStartUtc.AddMinutes(-bookingOptions.Value.AssignBeforeSlotMinutes)
            : null;

    /// <summary>"Street/landmark, Municipality-Ward", as the worker will see it once the job is accepted.</summary>
    public async Task<string> AddressTextAsync(Address address, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(address);
        var area = await (from ward in db.Set<Ward>().AsNoTracking()
                          join municipality in db.Set<Municipality>().AsNoTracking()
                              on ward.MunicipalityId equals municipality.Id
                          where ward.Id == address.WardId
                          select new { municipality.NameEn, ward.WardNo })
            .FirstAsync(ct).ConfigureAwait(false);
        return $"{address.StreetLandmark}, {area.NameEn}-{area.WardNo}";
    }

    /// <summary>The category's commission in force now; 0 when none has been set.</summary>
    public async Task<decimal> CommissionPercentAsync(int categoryId, CancellationToken ct)
    {
        var now = clock.UtcNow.UtcDateTime;
        return await db.Set<CommissionRule>()
            .Where(r => r.CategoryId == categoryId && r.EffectiveFrom <= now
                                                   && (r.EffectiveTo == null || r.EffectiveTo > now))
            .OrderByDescending(r => r.EffectiveFrom)
            .Select(r => (decimal?)r.CommissionPercent)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false) ?? 0m;
    }
}
