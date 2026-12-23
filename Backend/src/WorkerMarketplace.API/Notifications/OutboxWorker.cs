using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Notifications;

namespace WorkerMarketplace.API.Notifications;

/// <summary>
/// Runs the outbox processor in the background (every 5 seconds by default): saved events become notifications and
/// pushes (D-096). Errors are logged and the next round tries again.
/// </summary>
internal sealed partial class OutboxWorker(
    IServiceScopeFactory scopes,
    IOptions<NotificationOptions> options,
    ILogger<OutboxWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.WorkerEnabled)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.WorkerIntervalSeconds));
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                // Keep going while there is a backlog; wait for the next tick once a round finds nothing.
                int handled;
                do
                {
                    await using var scope = scopes.CreateAsyncScope();
                    handled = await scope.ServiceProvider.GetRequiredService<OutboxProcessor>()
                        .ProcessDueAsync(stoppingToken).ConfigureAwait(false);
                }
                while (handled >= options.Value.BatchSize && !stoppingToken.IsCancellationRequested);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                LogFailed(error);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The outbox worker failed; it will run again next round")]
    private partial void LogFailed(Exception error);
}
