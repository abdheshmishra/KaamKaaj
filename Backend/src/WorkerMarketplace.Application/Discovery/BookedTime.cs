using WorkerMarketplace.Core.Bookings;

namespace WorkerMarketplace.Application.Discovery;

/// <summary>
/// A booking that holds a provider's time: a request waiting for an answer or an accepted job, with the member doing
/// it when one is assigned.
/// </summary>
internal sealed record BookedTime(long BookingId, TimeSlot Slot, BookingStatus Status, long? MemberUserId)
{
    /// <summary>An accepted company job with no member yet; it uses up one free member.</summary>
    public bool IsWaitingForMember => MemberUserId is null && Status != BookingStatus.Requested;

    public bool Overlaps(TimeSlot other) => Slot.StartUtc < other.EndUtc && Slot.EndUtc > other.StartUtc;
}
