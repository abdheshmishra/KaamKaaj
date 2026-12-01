using System.Globalization;
using WorkerMarketplace.Application.Providers.Contracts;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

/// <summary>
/// Weekly hours rules shared by sign-up and settings: local "HH:mm" times in Kathmandu, 30-minute steps, start
/// before end, no overlapping periods within a day, and each day at most once.
/// </summary>
internal static class WeeklyHours
{
    private const string TimeFormat = "HH:mm";

    /// <summary>The checked week: as the API shows it, and as rows to store.</summary>
    public sealed record Parsed(List<DayView> Days, List<(byte Day, TimeOnly Start, TimeOnly End)> Ranges);

    public static Parsed Parse(IReadOnlyList<DayInput> weekly, bool allowEmptyWeek)
    {
        var days = new List<DayView>();
        var allRanges = new List<(byte, TimeOnly, TimeOnly)>();
        for (var dayIndex = 0; dayIndex < weekly.Count; dayIndex++)
        {
            var day = weekly[dayIndex];
            if (day.DayOfWeek is not (>= 0 and <= 6) || days.Any(x => x.DayOfWeek == day.DayOfWeek))
            {
                throw ProviderErrors.Field($"weekly[{dayIndex}].dayOfWeek", "INVALID_FORMAT",
                    "Each day (0 = Sunday … 6 = Saturday) may appear once.");
            }

            var ordered = ParseDay(day, dayIndex).OrderBy(x => x.Start).ToList();
            var dayOfWeek = day.DayOfWeek!.Value;
            days.Add(new DayView(dayOfWeek, ordered.Select(x => new RangeView(Text(x.Start), Text(x.End))).ToList()));
            allRanges.AddRange(ordered.Select(x => ((byte)dayOfWeek, x.Start, x.End)));
        }

        if (!allowEmptyWeek && allRanges.Count == 0)
        {
            throw ProviderErrors.Field("weekly", "REQUIRED", "Add at least one working period in the week.");
        }

        return new Parsed(days.OrderBy(x => x.DayOfWeek).ToList(), allRanges);
    }

    /// <summary>Stored rules in the API shape, grouped by day.</summary>
    public static List<DayView> ToDays(IEnumerable<AvailabilityRule> rules) =>
        rules.GroupBy(r => (int)r.DayOfWeek)
            .OrderBy(g => g.Key)
            .Select(g => new DayView(g.Key, g.OrderBy(r => r.StartTime)
                .Select(r => new RangeView(Text(r.StartTime), Text(r.EndTime)))
                .ToList()))
            .ToList();

    /// <summary>Days already checked (for example from a draft) as rows to store.</summary>
    public static List<(byte Day, TimeOnly Start, TimeOnly End)> ToRanges(IEnumerable<DayView> days) =>
        days.SelectMany(day => day.Ranges.Select(range => (
                (byte)day.DayOfWeek,
                TimeOnly.Parse(range.Start, CultureInfo.InvariantCulture),
                TimeOnly.Parse(range.End, CultureInfo.InvariantCulture))))
            .ToList();

    private static List<(TimeOnly Start, TimeOnly End)> ParseDay(DayInput day, int dayIndex)
    {
        var ranges = new List<(TimeOnly Start, TimeOnly End)>();
        for (var rangeIndex = 0; rangeIndex < (day.Ranges?.Count ?? 0); rangeIndex++)
        {
            var field = $"weekly[{dayIndex}].ranges[{rangeIndex}]";
            var start = ParseTime(day.Ranges![rangeIndex].Start);
            var end = ParseTime(day.Ranges[rangeIndex].End);
            if (start is null || end is null)
            {
                throw ProviderErrors.Field(field, "INVALID_FORMAT");
            }

            if (start.Value.Minute % 30 != 0 || end.Value.Minute % 30 != 0)
            {
                throw ProviderErrors.Field(field, "TIME_STEP", "Use 30-minute steps (e.g. 09:00, 09:30).");
            }

            if (start >= end)
            {
                throw ProviderErrors.Field(field, "END_BEFORE_START");
            }

            if (ranges.Any(x => start < x.End && x.Start < end))
            {
                throw ProviderErrors.Field(field, "RANGE_OVERLAP");
            }

            ranges.Add((start.Value, end.Value));
        }

        return ranges;
    }

    private static TimeOnly? ParseTime(string? text) =>
        TimeOnly.TryParseExact(text, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            ? time
            : null;

    private static string Text(TimeOnly time) => time.ToString(TimeFormat, CultureInfo.InvariantCulture);
}
