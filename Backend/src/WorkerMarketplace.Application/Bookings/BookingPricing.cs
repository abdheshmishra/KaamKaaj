using System.Globalization;
using WorkerMarketplace.Application.Bookings.Contracts;
using WorkerMarketplace.Core.Catalog;

namespace WorkerMarketplace.Application.Bookings;

/// <summary>
/// Turns the provider's rate into the price the customer sees. Per-unit and per-hour services multiply by the
/// quantity; "starting from" services show the starting price (the final price is agreed on site).
/// </summary>
internal static class BookingPricing
{
    public const string PaymentAfterCompletion = "AfterCompletion";
    public const string FreeUntilTravel = "ProviderStartsTravel";

    public sealed record Price(decimal UnitPrice, decimal EstimatedTotal, IReadOnlyList<PriceLine> Lines);

    public static Price Calculate(Service service, decimal rate, int? quantity)
    {
        if (service.PriceBasis is PriceBasis.PerUnit or PriceBasis.PerHour && quantity is { } count)
        {
            var total = rate * count;
            var unit = service.UnitNameEn ?? (service.PriceBasis == PriceBasis.PerHour ? "hours" : "units");
            var label = string.Create(CultureInfo.InvariantCulture, $"Rs. {rate:0.##} × {count} {unit}");
            return new Price(rate, total, [new PriceLine(label, total)]);
        }

        var lineLabel = service.PriceBasis == PriceBasis.StartingFrom ? "Starting price" : "Fixed price";
        return new Price(rate, rate, [new PriceLine(lineLabel, rate)]);
    }

    public static string? VisitFeeDisclosure(decimal? visitFee) =>
        visitFee is > 0 ? "Charged if you cancel after the provider starts travelling." : null;
}
