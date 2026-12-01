using WorkerMarketplace.Core.Catalog;

namespace WorkerMarketplace.Application.Providers;

/// <summary>Price rules for the services a provider offers.</summary>
internal static class ServicePricing
{
    /// <summary>Services booked at a fixed price need a provider rate; quotation-only services do not.</summary>
    public static bool IsFixedPrice(BookingMode mode) => mode is BookingMode.FixedPrice or BookingMode.Both;

    /// <summary>True when the rate is below the service's minimum or above its maximum price.</summary>
    public static bool IsOutsideRange(decimal? rate, Service service) =>
        rate < service.MinPrice || rate > service.MaxPrice;
}
