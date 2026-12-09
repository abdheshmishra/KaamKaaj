using WorkerMarketplace.Application.Discovery;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Customers;

namespace WorkerMarketplace.Application.Bookings;

/// <summary>A booking request that passed every check: what will be booked, with whom, when and for how much.</summary>
internal sealed record BookingPlan(
    Service Service,
    Address Address,
    ProviderCalendar Provider,
    TimeSlot Slot,
    int? Quantity,
    BookingPricing.Price Price,
    int ResponseWindowMinutes,
    DateTime ResponseDueAtUtc);
