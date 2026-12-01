namespace WorkerMarketplace.Application.Abstractions;

/// <summary>
/// The current time. Business code asks this instead of <c>DateTime.UtcNow</c>, so tests can control time
/// (OTP expiry, response windows, review deadlines).
/// </summary>
public interface IClock
{
    /// <summary>Current time in UTC (the database stores UTC only).</summary>
    DateTimeOffset UtcNow { get; }
}
