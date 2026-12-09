using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Discovery;
using WorkerMarketplace.Core.Bookings;

namespace WorkerMarketplace.Application.Bookings;

/// <summary>
/// Whether a provider can take one more job at a time. Run under the provider lock
/// (<see cref="IBookingCalendar.LockProviderAsync"/>) so the answer can't change before the booking is saved.
/// </summary>
public sealed class BookingClashes(IAppDbContext db)
{
    /// <summary>
    /// An individual worker already has a job overlapping the slot. A new request also clashes with requests still
    /// waiting for an answer, so one worker never holds two requests for the same time.
    /// </summary>
    public Task<bool> IndividualIsBusyAsync(long providerId, TimeSlot slot, long? exceptBookingId,
        bool countWaitingRequests, CancellationToken ct)
    {
        var statuses = countWaitingRequests
            ? BookingStatuses.HoldingTime.Append(BookingStatus.Requested).ToList()
            : BookingStatuses.HoldingTime.ToList();
        return db.Set<Booking>().AnyAsync(b => b.ProviderId == providerId
                                               && b.Id != exceptBookingId
                                               && statuses.Contains(b.Status)
                                               && b.SlotStart < slot.EndUtc
                                               && b.SlotEnd > slot.StartUtc, ct);
    }

    /// <summary>
    /// A company can take one more job in the slot when it has more free members than accepted jobs still waiting
    /// for a member in that slot. Requests not yet accepted don't count.
    /// </summary>
    internal async Task<bool> CompanyHasRoomAsync(ProviderCalendar company, TimeSlot slot, long? exceptBookingId,
        CancellationToken ct)
    {
        var freeMembers = company.CountFreeMembersAt(slot);
        var waitingForMember = await db.Set<Booking>().CountAsync(b => b.ProviderId == company.Provider.Id
                                                                       && b.Id != exceptBookingId
                                                                       && b.Status == BookingStatus.Assigned
                                                                       && b.SlotStart < slot.EndUtc
                                                                       && b.SlotEnd > slot.StartUtc, ct)
            .ConfigureAwait(false);
        return freeMembers > waitingForMember;
    }
}
