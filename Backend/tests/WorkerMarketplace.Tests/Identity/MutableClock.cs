using WorkerMarketplace.Application.Abstractions;

namespace WorkerMarketplace.Tests.Identity;

/// <summary>A clock the test can move forward, to check expiry and waiting rules without waiting.</summary>
public sealed class MutableClock(DateTimeOffset start) : IClock
{
    public DateTimeOffset UtcNow { get; set; } = start;

    public void Advance(TimeSpan by) => UtcNow += by;
}
