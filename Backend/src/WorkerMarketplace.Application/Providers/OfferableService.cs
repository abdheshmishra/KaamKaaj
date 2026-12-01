using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Catalog;

namespace WorkerMarketplace.Application.Providers;

/// <summary>A catalog service a provider wants to offer, with whether it and its category are open.</summary>
internal sealed record OfferableService(Service Service, bool CategoryIsActive)
{
    /// <summary>Both the service and its category are active, so it can be offered.</summary>
    public bool IsOpen => Service.IsActive && CategoryIsActive;

    /// <summary>Loads the chosen services (by public id) with their category's state.</summary>
    public static async Task<List<OfferableService>> LoadAsync(IAppDbContext db, IReadOnlyList<Guid> publicIds,
        CancellationToken ct)
    {
        var rows = await (from service in db.Set<Service>()
                          join category in db.Set<ServiceCategory>() on service.CategoryId equals category.Id
                          where publicIds.Contains(service.PublicId)
                          select new { service, CategoryIsActive = category.IsActive })
            .ToListAsync(ct).ConfigureAwait(false);
        return rows.Select(row => new OfferableService(row.service, row.CategoryIsActive)).ToList();
    }
}
