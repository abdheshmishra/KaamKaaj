using WorkerMarketplace.Application.Abstractions;

namespace WorkerMarketplace.Infrastructure.Services;

internal sealed class SystemClock(TimeProvider timeProvider) : IClock
{
    public DateTimeOffset UtcNow => timeProvider.GetUtcNow();
}
