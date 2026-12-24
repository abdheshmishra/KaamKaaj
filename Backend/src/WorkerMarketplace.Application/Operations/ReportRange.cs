using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Application.Operations;

/// <summary>Date ranges for the dashboard and reports: Nepal days, at most 366, never in the future.</summary>
public static class ReportRange
{
    public const int MaxDays = 366;
    public const string Invalid = "DATE_RANGE_INVALID";

    /// <summary>The range to use; when both ends are missing and <paramref name="required"/> is false, the last 30 days.</summary>
    public static (DateOnly From, DateOnly To) Resolve(DateOnly? from, DateOnly? to, IClock clock, bool required)
    {
        ArgumentNullException.ThrowIfNull(clock);
        var today = NepalCalendar.Today(clock);
        if (from is null && to is null && !required)
        {
            return (today.AddDays(-29), today);
        }

        if (from is null || to is null)
        {
            throw Error(from is null ? "from" : "to", "Choose both a start and an end date.");
        }

        if (to < from || to.Value.DayNumber - from.Value.DayNumber + 1 > MaxDays)
        {
            throw Error("to", $"Choose an end date on or after the start, at most {MaxDays} days later.");
        }

        if (to > today)
        {
            throw Error("to", "The end date can't be in the future.");
        }

        return (from.Value, to.Value);
    }

    private static AppException Error(string field, string message) =>
        new(ErrorKind.BusinessRule, ErrorCodes.ValidationFailed, message,
            new Dictionary<string, string[]> { [field] = [Invalid] });
}
