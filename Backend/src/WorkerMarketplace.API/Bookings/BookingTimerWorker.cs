using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Bookings;

namespace WorkerMarketplace.API.Bookings;

/// <summary>
/// Runs the booking timers in the background, every minute by default: requests the provider did not answer in time
/// are cancelled. Errors are logged and the next round tries again.
/// </summary>
internal sealed partial class BookingTimerWorker(
    IServiceScopeFactory scopes,
    IOptions<BookingOptions> options,
    ILogger<BookingTimerWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.TimersEnabled)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.TimerIntervalSeconds));
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var timers = scope.ServiceProvider.GetRequiredService<BookingTimers>();
                var cancelled = await timers.CancelUnansweredRequestsAsync(stoppingToken).ConfigureAwait(false);
                if (cancelled > 0)
                {
                    LogCancelled(cancelled);
                }
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                LogFailed(error);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Cancelled {Count} unanswered booking requests")]
    private partial void LogCancelled(int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "The booking timers failed; they will run again next round")]
    private partial void LogFailed(Exception error);
}
