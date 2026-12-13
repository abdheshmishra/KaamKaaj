namespace WorkerMarketplace.Application.Trust;

/// <summary>
/// Support answers from 9:00 to 18:00 Kathmandu time every day. Case due dates count only those hours: a first
/// answer within 4 support hours, and a dispute settled within 3 support days.
/// </summary>
internal static class SupportHours
{
    public const int FirstResponseHours = 4;
    public const int DisputeResolutionDays = 3;

    private const int KathmanduOffsetMinutes = 345;
    private static readonly TimeSpan Opens = TimeSpan.FromHours(9);
    private static readonly TimeSpan Closes = TimeSpan.FromHours(18);

    /// <summary>When a dispute raised at <paramref name="raisedAtUtc"/> must be answered and settled, in UTC.</summary>
    public static (DateTime FirstResponseDueUtc, DateTime ResolutionDueUtc) DisputeDueDates(DateTime raisedAtUtc) =>
        (Add(raisedAtUtc, TimeSpan.FromHours(FirstResponseHours)),
            Add(raisedAtUtc, (Closes - Opens) * DisputeResolutionDays));

    /// <summary>Moves forward by the given amount of support time, skipping the hours when support is closed.</summary>
    public static DateTime Add(DateTime startUtc, TimeSpan supportTime)
    {
        var local = startUtc.AddMinutes(KathmanduOffsetMinutes);
        var remaining = supportTime;
        while (true)
        {
            var opens = local.Date + Opens;
            var closes = local.Date + Closes;
            if (local < opens)
            {
                local = opens;
            }
            else if (local >= closes)
            {
                local = local.Date.AddDays(1) + Opens;
                continue;
            }

            var leftToday = closes - local;
            if (remaining <= leftToday)
            {
                return DateTime.SpecifyKind(local + remaining, DateTimeKind.Utc).AddMinutes(-KathmanduOffsetMinutes);
            }

            remaining -= leftToday;
            local = local.Date.AddDays(1) + Opens;
        }
    }
}
