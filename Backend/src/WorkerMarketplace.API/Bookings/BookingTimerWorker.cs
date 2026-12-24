using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Quotes;

namespace WorkerMarketplace.API.Bookings;

/// <summary>
/// Runs the booking timers in the background, every minute by default: requests the provider did not answer in time
/// are cancelled, company admins are reminded to pick a member, and company jobs still without a member at the start
/// time are cancelled. Errors are logged and the next round tries again.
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
                var unanswered = await timers.CancelUnansweredRequestsAsync(stoppingToken).ConfigureAwait(false);
                await timers.RemindOverdueAssignmentsAsync(stoppingToken).ConfigureAwait(false);
                var unassigned = await timers.CancelUnassignedJobsAsync(stoppingToken).ConfigureAwait(false);
                await timers.CancelWithoutNewPriceAsync(stoppingToken).ConfigureAwait(false);
                await scope.ServiceProvider.GetRequiredService<JobRequestTimers>()
                    .ExpireRequestsAsync(stoppingToken).ConfigureAwait(false);
                await scope.ServiceProvider.GetRequiredService<Application.Trust.CaseFollowUps>()
                    .OpenDueAsync(stoppingToken).ConfigureAwait(false);
                if (unanswered + unassigned > 0)
                {
                    LogCancelled(unanswered, unassigned);
                }
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                LogFailed(error);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Cancelled {Unanswered} unanswered requests and {Unassigned} company jobs with no member")]
    private partial void LogCancelled(int unanswered, int unassigned);

    [LoggerMessage(Level = LogLevel.Error, Message = "The booking timers failed; they will run again next round")]
    private partial void LogFailed(Exception error);
}
