namespace WorkerMarketplace.Infrastructure.Persistence;

/// <summary>
/// Nepal Standard Time is a fixed UTC+05:45 (no daylight saving). The database stores Nepal time; code and the API
/// use UTC.
/// </summary>
public static class NepalTime
{
    public static readonly TimeSpan Offset = new(5, 45, 0);

    /// <summary>SQL default for "now" in Nepal time.</summary>
    public const string NowSql = "DATEADD(MINUTE, 345, SYSUTCDATETIME())";

    public static DateTime FromUtc(DateTime utc)
    {
        var utcValue = utc.Kind == DateTimeKind.Utc ? utc : utc.ToUniversalTime();
        return DateTime.SpecifyKind(utcValue + Offset, DateTimeKind.Unspecified);
    }

    public static DateTime ToUtc(DateTime nepal) => DateTime.SpecifyKind(nepal - Offset, DateTimeKind.Utc);
}
