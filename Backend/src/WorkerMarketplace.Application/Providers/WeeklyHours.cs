using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

/// <summary>
/// Weekly hours rules shared by sign-up and settings (P-07): local "HH:mm" in Kathmandu time, 30-minute steps, start before
/// end, no overlaps within a day, each day at most once.
/// </summary>
internal static class WeeklyHours
{
    public sealed record Parsed(List<DayView> Days, List<(byte Day, TimeOnly Start, TimeOnly End)> Ranges);

    public static Parsed Parse(IReadOnlyList<DayInput> weekly, bool allowEmptyWeek)
    {
        var days = new List<DayView>();
        var all = new List<(byte, TimeOnly, TimeOnly)>();
        for (var d = 0; d < weekly.Count; d++)
        {
            var day = weekly[d];
            if (day.DayOfWeek is not (>= 0 and <= 6) || days.Any(x => x.DayOfWeek == day.DayOfWeek))
            {
                throw Field($"weekly[{d}].dayOfWeek", "INVALID_FORMAT", "Each day (0 = Sunday … 6 = Saturday) may appear once.");
            }

            var ranges = new List<(TimeOnly Start, TimeOnly End)>();
            for (var r = 0; r < (day.Ranges?.Count ?? 0); r++)
            {
                var field = $"weekly[{d}].ranges[{r}]";
                var start = AvailabilityInputValidator.ParseTime(day.Ranges![r].Start);
                var end = AvailabilityInputValidator.ParseTime(day.Ranges[r].End);
                if (start is null || end is null)
                {
                    throw Field(field, "INVALID_FORMAT");
                }

                if (start.Value.Minute % 30 != 0 || end.Value.Minute % 30 != 0)
                {
                    throw Field(field, "TIME_STEP", "Use 30-minute steps (e.g. 09:00, 09:30).");
                }

                if (start >= end)
                {
                    throw Field(field, "END_BEFORE_START");
                }

                if (ranges.Any(x => start < x.End && x.Start < end))
                {
                    throw Field(field, "RANGE_OVERLAP");
                }

                ranges.Add((start.Value, end.Value));
            }

            var ordered = ranges.OrderBy(x => x.Start).ToList();
            days.Add(new DayView(day.DayOfWeek!.Value, ordered.Select(x => new RangeView(Text(x.Start), Text(x.End))).ToList()));
            all.AddRange(ordered.Select(x => ((byte)day.DayOfWeek.Value, x.Start, x.End)));
        }

        if (!allowEmptyWeek && all.Count == 0)
        {
            throw Field("weekly", "REQUIRED", "Add at least one working period in the week.");
        }

        return new Parsed(days.OrderBy(x => x.DayOfWeek).ToList(), all);
    }

    /// <summary>Stored rules → the API shape, grouped by day.</summary>
    public static List<DayView> ToDays(IEnumerable<AvailabilityRule> rules) =>
        rules.GroupBy(r => (int)r.DayOfWeek).OrderBy(g => g.Key)
            .Select(g => new DayView(g.Key, g.OrderBy(r => r.StartLocalTime).Select(r => new RangeView(Text(r.StartLocalTime), Text(r.EndLocalTime))).ToList()))
            .ToList();

    private static string Text(TimeOnly t) => t.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);

    private static AppException Field(string field, string code, string message = "Please check the highlighted fields.") =>
        new(ErrorKind.BusinessRule, ErrorCodes.ValidationFailed, message, new Dictionary<string, string[]> { [field] = [code] });
}
