using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Discovery;

/// <summary>
/// One provider who offers the service in the ward, with what is needed to tell whether they are free at a given
/// time: weekly hours, days off and (for a company) its members who can take jobs.
/// </summary>
internal sealed class ProviderCalendar
{
    public required CandidateProvider Provider { get; init; }

    /// <summary>The individual's or the company's own weekly hours.</summary>
    public required IReadOnlyList<AvailabilityRule> Hours { get; init; }

    /// <summary>The individual's days off, or the company's closed days.</summary>
    public required IReadOnlySet<DateOnly> DaysOff { get; init; }

    /// <summary>Company members who can take jobs (on duty, ID checked, account active). Empty for individuals.</summary>
    public required IReadOnlyList<MemberCalendar> Members { get; init; }

    /// <summary>
    /// True when the slot fits the provider's weekly hours and is not a day off. A company also needs at least one
    /// member free at that time (inside their own hours, or the company's when they have none, and not on a day off).
    /// Bookings already taken are checked by the booking code.
    /// </summary>
    public bool IsFreeAt(TimeSlot slot)
    {
        var localStart = SlotGrid.ToNepal(slot.StartUtc);
        var date = DateOnly.FromDateTime(localStart);
        if (DaysOff.Contains(date) || !FitsHours(Hours, slot))
        {
            return false;
        }

        if (Provider.Type == ProviderType.Individual)
        {
            return true;
        }

        return CountFreeMembersAt(slot) > 0;
    }

    /// <summary>
    /// Company members whose own hours (or the company's, when they have none) cover the slot and who are not on a day
    /// off. Jobs they already have are checked by the caller.
    /// </summary>
    public int CountFreeMembersAt(TimeSlot slot)
    {
        if (!IsOpenAt(slot))
        {
            return 0;
        }

        var date = DateOnly.FromDateTime(SlotGrid.ToNepal(slot.StartUtc));

        return Members.Count(member => !member.DaysOff.Contains(date)
                                       && FitsHours(member.Hours.Count > 0 ? member.Hours : Hours, slot));
    }

    /// <summary>The slot fits the provider's own weekly hours and is not one of its days off.</summary>
    public bool IsOpenAt(TimeSlot slot) =>
        !DaysOff.Contains(DateOnly.FromDateTime(SlotGrid.ToNepal(slot.StartUtc))) && FitsHours(Hours, slot);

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

/// <summary>A company member who can take jobs, with their own hours (empty = follows the company) and days off.</summary>
internal sealed record MemberCalendar(long UserId, IReadOnlyList<AvailabilityRule> Hours, IReadOnlySet<DateOnly> DaysOff);

/// <summary>A provider who offers the service in the ward, with the facts shown in search results.</summary>
internal sealed record CandidateProvider(
    long Id,
    Guid PublicId,
    ProviderType Type,
    string DisplayName,
    long? PhotoFileId,
    decimal? RatingAverage,
    int RatingCount,
    int CompletedJobCount,
    DateOnly? MemberSince,
    decimal Rate);
