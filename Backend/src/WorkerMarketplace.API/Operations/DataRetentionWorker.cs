using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Operations;

namespace WorkerMarketplace.API.Operations;

/// <summary>
/// Runs the data-keeping job (D-130) ten minutes after start-up and then every 6 hours. Each run handles at most
/// <see cref="DataRetention.BatchSize"/> files of each kind, so a backlog clears over a few runs. Switched off with the
/// booking timers (tests, tools).
/// </summary>
internal sealed partial class DataRetentionWorker(
    IServiceScopeFactory scopes,
    IOptions<BookingOptions> options,
    ILogger<DataRetentionWorker> logger) : BackgroundService
{
    private static readonly TimeSpan FirstRun = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan Interval = TimeSpan.FromHours(6);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.TimersEnabled)
        {
            return;
        }

        await Task.Delay(FirstRun, stoppingToken).ConfigureAwait(false);
        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var run = await scope.ServiceProvider.GetRequiredService<DataRetention>().RunAsync(stoppingToken)
                    .ConfigureAwait(false);
                if (run.Total > 0)
                {
                    LogRemoved(run.UnattachedUploads, run.IdempotencyRecords, run.RejectedDocuments, run.BookingPhotos);
                }
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                LogFailed(error);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Data keeping removed {Uploads} unattached uploads, {Records} saved request answers, {Documents} rejected application documents, {Photos} booking photos")]
    private partial void LogRemoved(int uploads, int records, int documents, int photos);

    [LoggerMessage(Level = LogLevel.Error, Message = "The data-keeping job failed; it will run again next time")]
    private partial void LogFailed(Exception error);
}
