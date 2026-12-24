using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Discovery.Contracts;
using WorkerMarketplace.Application.Providers;

namespace WorkerMarketplace.Application.Discovery;

/// <summary>The start times customers can pick for a service in a ward on one day.</summary>
public sealed class ServiceSlotsService(
    IClock clock,
    IOptions<DiscoveryOptions> options,
    BookingRequestChecks checks,
    EligibleProviderFinder finder)
{
    public async Task<ServiceSlots> SlotsAsync(Guid serviceId, int wardId, DateOnly date, int? quantity,
        CancellationToken ct)
    {
        var service = await checks.FixedPriceServiceAsync(serviceId, ct).ConfigureAwait(false);
        await checks.EnsureWardEnabledAsync(wardId, ct).ConfigureAwait(false);
        var (firstDay, lastDay) = checks.BookingWindow(clock);
        if (date < firstDay || date > lastDay)
        {
            throw ProviderErrors.Field("date", "DATE_OUT_OF_WINDOW", "Please choose a day in the next two weeks.");
        }

        var checkedQuantity = checks.CheckQuantity(service, quantity);
        var length = SlotGrid.LengthFor(service, checkedQuantity);
        var calendars = await finder.FindForBrowsingAsync(service, wardId, date, date, null, ct).ConfigureAwait(false);
        var now = clock.UtcNow.UtcDateTime;
        var slots = SlotGrid.SlotsOn(date, length)
            .Where(slot => slot.StartUtc > now)
            .Select(slot => new SlotItem(slot.StartUtc, slot.EndUtc, SlotGrid.LocalStartText(slot.StartUtc),
                calendars.Any(calendar => calendar.IsFreeAt(slot))))
            .ToList();

        var windows = new ResponseWindows(options.Value.SameDayResponseMinutes, options.Value.ScheduledResponseMinutes);
        return new ServiceSlots(service.PublicId, wardId, date, SlotGrid.TimeZone, windows, (int)length.TotalMinutes,
            slots);
    }
}
