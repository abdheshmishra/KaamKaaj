using WorkerMarketplace.Application.Abstractions;

namespace WorkerMarketplace.Application.Providers;

/// <summary>Dates as people in Nepal see them. Kathmandu is UTC+5:45 all year (no daylight saving).</summary>
internal static class NepalCalendar
{
    private const int OffsetMinutes = 345;

    public static DateOnly Today(IClock clock) =>
        DateOnly.FromDateTime(clock.UtcNow.UtcDateTime.AddMinutes(OffsetMinutes));

    /// <summary>The start of a Kathmandu date, as UTC.</summary>
    public static DateTime StartOfDayUtc(DateOnly nepalDate) =>
        DateTime.SpecifyKind(nepalDate.ToDateTime(TimeOnly.MinValue).AddMinutes(-OffsetMinutes), DateTimeKind.Utc);

    /// <summary>Full years of age on the given day.</summary>
    public static int AgeOn(DateOnly dateOfBirth, DateOnly today)
    {
        var age = today.Year - dateOfBirth.Year;
        return dateOfBirth.AddYears(age) > today ? age - 1 : age;
    }

    /// <summary>Providers must be 18 or older.</summary>
    public static bool IsUnder18(DateOnly dateOfBirth, DateOnly today) => dateOfBirth.AddYears(18) > today;
}
