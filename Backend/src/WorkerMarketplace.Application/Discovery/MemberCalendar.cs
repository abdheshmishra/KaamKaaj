using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Discovery;

/// <summary>A company member who can take jobs, with their own hours (empty = company hours) and days off.</summary>
internal sealed record MemberCalendar(
    long UserId,
    IReadOnlyList<AvailabilityRule> Hours,
    IReadOnlySet<DateOnly> DaysOff);
