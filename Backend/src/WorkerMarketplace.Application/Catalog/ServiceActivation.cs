using WorkerMarketplace.Core.Catalog;

namespace WorkerMarketplace.Application.Catalog;

/// <summary>
/// What a service needs before it can be offered: a Nepali name and, unless it is quotation-only, a price range.
/// The database checks the same rule.
/// </summary>
internal static class ServiceActivation
{
    /// <summary>The error codes of what still stops the service from being activated (empty when nothing).</summary>
    public static List<string> BlockedBy(Service service)
    {
        var blocked = new List<string>();
        if (string.IsNullOrWhiteSpace(service.NameNe))
        {
            blocked.Add(CatalogErrors.NepaliNameRequired);
        }

        var needsPrice = service.BookingMode != BookingMode.Quotation;
        var hasPrice = service.PriceBasis is not null && service.MinPrice is not null && service.MaxPrice is not null;
        if (needsPrice && !hasPrice)
        {
            blocked.Add(CatalogErrors.PriceRangeRequired);
        }

        return blocked;
    }

    /// <summary>
    /// The missing items as field errors; the price item is reported on <paramref name="priceField"/>.
    /// </summary>
    public static Dictionary<string, string[]> AsFieldErrors(List<string> blocked, string priceField) =>
        blocked.ToDictionary(
            code => code == CatalogErrors.PriceRangeRequired ? priceField : "nameNe",
            code => new[] { code });
}
