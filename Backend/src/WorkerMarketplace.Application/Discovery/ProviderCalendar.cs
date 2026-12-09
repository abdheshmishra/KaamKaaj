using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Discovery;

/// <summary>
/// One provider with everything needed to tell whether they can take a job at a given time: weekly hours, days off,
/// (for a company) its members who can take jobs, and the bookings that already hold their time.
/// Search, booking, accepting and assigning all ask this one class, so they always agree.
/// </summary>
internal sealed class ProviderCalendar
{
    public required CandidateProvider Provider { get; init; }

    /// <summary>The individual's or the company's own weekly hours.</summary>
    public required IReadOnlyList<AvailabilityRule> Hours { get; init; }

    /// <summary>The individual's days off, or the company's closed days.</summary>
    public required IReadOnlySet<DateOnly> DaysOff { get; init; }

    /// <summary>Company members who can take jobs (on duty, ID checked, active). Empty for individuals.</summary>
    public required IReadOnlyList<MemberCalendar> Members { get; init; }

    /// <summary>Requests waiting for an answer and accepted jobs, around the days asked for.</summary>
    public required IReadOnlyList<BookedTime> Booked { get; init; }

    /// <summary>Whether a customer can book this provider at that time.</summary>
    public bool IsFreeAt(TimeSlot slot) =>
        Provider.Type == ProviderType.Individual
            ? IsOpenAt(slot) && !IsBookedAt(slot, exceptBookingId: null)
            : HasRoomAt(slot, exceptBookingId: null);

    /// <summary>The slot fits the provider's own weekly hours and is not one of its days off.</summary>
    public bool IsOpenAt(TimeSlot slot) =>
        !DaysOff.Contains(DayOf(slot)) && FitsHours(Hours, slot);

    /// <summary>An individual already has a request or job overlapping the slot (other than the one given).</summary>
    public bool IsBookedAt(TimeSlot slot, long? exceptBookingId) =>
        Booked.Any(booked => booked.BookingId != exceptBookingId && booked.Overlaps(slot));

    /// <summary>
    /// A company can take one more job in the slot when it has more free members than accepted jobs still waiting
    /// for a member in that slot. Requests not yet accepted don't count.
    /// </summary>
    public bool HasRoomAt(TimeSlot slot, long? exceptBookingId)
    {
        var waitingForMember = Booked.Count(booked => booked.BookingId != exceptBookingId
                                                      && booked.IsWaitingForMember
                                                      && booked.Overlaps(slot));
        return FreeMembersAt(slot, exceptBookingId).Count > waitingForMember;
    }

    /// <summary>
    /// Company members who work at that time (their own hours, or the company's when they have none), are not on a
    /// day off and have no other job then.
    /// </summary>
    public IReadOnlyList<long> FreeMembersAt(TimeSlot slot, long? exceptBookingId) =>
        IsOpenAt(slot)
            ? Members.Where(member => MemberProblemAt(member, slot, exceptBookingId) is null)
                .Select(member => member.UserId).ToList()
            : [];

    /// <summary>
    /// Why this member can't do a job at that time, or null when they can: <c>DAY_OFF</c>, <c>OUTSIDE_HOURS</c> or
    /// <c>SLOT_TAKEN</c> (another job then). Members not in <see cref="Members"/> are checked by the caller first.
    /// </summary>
    public string? MemberProblemAt(long memberUserId, TimeSlot slot, long? exceptBookingId)
    {
        var member = Members.FirstOrDefault(m => m.UserId == memberUserId);
        return member is null ? "OFF_DUTY" : MemberProblemAt(member, slot, exceptBookingId);
    }

    private string? MemberProblemAt(MemberCalendar member, TimeSlot slot, long? exceptBookingId)
    {
        var day = DayOf(slot);
        if (DaysOff.Contains(day) || member.DaysOff.Contains(day))
        {
            return "DAY_OFF";
        }

        if (!FitsHours(member.Hours.Count > 0 ? member.Hours : Hours, slot))
        {
            return "OUTSIDE_HOURS";
        }

        var busy = Booked.Any(booked => booked.MemberUserId == member.UserId
                                        && booked.BookingId != exceptBookingId
                                        && booked.Overlaps(slot));
        return busy ? "SLOT_TAKEN" : null;
    }

    private static DateOnly DayOf(TimeSlot slot) => DateOnly.FromDateTime(SlotGrid.ToNepal(slot.StartUtc));

    /// <summary>The slot lies inside one weekly range on its day (Kathmandu time).</summary>
    private static bool FitsHours(IReadOnlyList<AvailabilityRule> hours, TimeSlot slot)
    {
        var localStart = SlotGrid.ToNepal(slot.StartUtc);
        var dayStart = localStart.Date;
        var fromMidnight = localStart - dayStart;
        var untilEnd = SlotGrid.ToNepal(slot.EndUtc) - dayStart;
        var dayOfWeek = (byte)localStart.DayOfWeek;
        return hours.Any(rule => rule.DayOfWeek == dayOfWeek
                                 && rule.StartTime.ToTimeSpan() <= fromMidnight
                                 && untilEnd <= rule.EndTime.ToTimeSpan());
    }
}
