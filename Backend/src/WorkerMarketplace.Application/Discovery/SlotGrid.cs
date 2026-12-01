using System.Globalization;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Core.Catalog;

namespace WorkerMarketplace.Application.Discovery;

/// <summary>
/// Booking times start on the hour or half hour, Kathmandu time. A slot is as long as the service's usual duration;
/// a per-hour job is longer when more hours are booked.
/// </summary>
internal static class SlotGrid
{
    public const string TimeZone = "Asia/Kathmandu";

    private const int StepMinutes = 30;
    private const int NepalOffsetMinutes = 345;

    public static TimeSpan LengthFor(Service service, int? quantity)
    {
        var usual = TimeSpan.FromMinutes(service.DefaultDurationMinutes);
        if (service.PriceBasis != PriceBasis.PerHour || quantity is not { } hours)
        {
            return usual;
        }

        var booked = TimeSpan.FromHours(hours);
        return booked > usual ? booked : usual;
    }

    public static bool IsOnGrid(DateTime startUtc)
    {
        var local = ToNepal(startUtc);
        return local.Minute % StepMinutes == 0 && local.Second == 0 && local.Millisecond == 0;
    }

    /// <summary>Every slot of the given length that starts and ends on this Kathmandu day.</summary>
    public static IEnumerable<TimeSlot> SlotsOn(DateOnly nepalDate, TimeSpan length)
    {
        var dayStart = NepalCalendar.StartOfDayUtc(nepalDate);
        var dayEnd = dayStart.AddDays(1);
        for (var start = dayStart; start + length <= dayEnd; start = start.AddMinutes(StepMinutes))
        {
            yield return new TimeSlot(start, start + length);
        }
    }

    public static DateTime ToNepal(DateTime utc) =>
        DateTime.SpecifyKind(utc.AddMinutes(NepalOffsetMinutes), DateTimeKind.Unspecified);

    public static DateOnly NepalDateOf(DateTime utc) => DateOnly.FromDateTime(ToNepal(utc));

    /// <summary>"09:30" — the slot's start as people in Kathmandu read it.</summary>
    public static string LocalStartText(DateTime utc) =>
        ToNepal(utc).ToString("HH:mm", CultureInfo.InvariantCulture);
}
