using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Geography;

namespace WorkerMarketplace.Application.Discovery;

/// <summary>
/// Checks shared by search, slots and a provider's free times: the service can be booked at a fixed price, the ward is
/// open for service, and the quantity suits the service.
/// </summary>
public sealed class BookingRequestChecks(IAppDbContext db, IOptions<DiscoveryOptions> options)
{
    /// <summary>An active service in an active category that can be booked at a fixed price.</summary>
    public async Task<Service> FixedPriceServiceAsync(Guid serviceId, CancellationToken ct)
    {
        var service = await (from candidate in db.Set<Service>().AsNoTracking()
                             join category in db.Set<ServiceCategory>().AsNoTracking()
                                 on candidate.CategoryId equals category.Id
                             where candidate.PublicId == serviceId && candidate.IsActive && category.IsActive
                             select candidate)
                          .FirstOrDefaultAsync(ct).ConfigureAwait(false)
                      ?? throw AppException.NotFound();
        if (service.BookingMode == BookingMode.Quotation)
        {
            throw ProviderErrors.Field("serviceId", "SERVICE_NOT_FIXED_PRICE",
                "This service is booked by asking for quotes.");
        }

        return service;
    }

    public async Task EnsureWardEnabledAsync(int wardId, CancellationToken ct)
    {
        var enabled = await db.Set<Ward>().AnyAsync(w => w.Id == wardId && w.IsEnabled, ct).ConfigureAwait(false);
        if (!enabled)
        {
            throw ProviderErrors.Field("wardId", "AREA_NOT_ENABLED", "We don't serve this area yet.");
        }
    }

    /// <summary>
    /// Per-unit and per-hour services need a whole quantity of at least 1 (per hour: at least the minimum hours).
    /// Too large a job is refused so the app can offer "Get quotes" instead. Other services ignore the quantity.
    /// </summary>
    public int? CheckQuantity(Service service, int? quantity)
    {
        if (service.PriceBasis is not (PriceBasis.PerUnit or PriceBasis.PerHour))
        {
            return null;
        }

        if (quantity is not { } amount)
        {
            throw ProviderErrors.Field("quantity", "REQUIRED", "Please choose how many.");
        }

        var minimum = service.PriceBasis == PriceBasis.PerHour ? Math.Max(1, (int)Math.Ceiling(service.MinHours ?? 1)) : 1;
        if (amount < minimum)
        {
            throw ProviderErrors.Field("quantity", "OUT_OF_RANGE");
        }

        var maximum = service.PriceBasis == PriceBasis.PerHour
            ? Math.Min(service.MaxQuantity, options.Value.MaxQuantityHours)
            : service.MaxQuantity;
        if (amount > maximum)
        {
            throw ProviderErrors.Field("quantity", "QUANTITY_TOO_LARGE", "This job is too large to book directly.");
        }

        return amount;
    }

    /// <summary>The days customers can choose: today up to the booking window, in Kathmandu.</summary>
    public (DateOnly First, DateOnly Last) BookingWindow(IClock clock)
    {
        var today = NepalCalendar.Today(clock);
        return (today, today.AddDays(options.Value.BookingDaysAhead - 1));
    }
}
