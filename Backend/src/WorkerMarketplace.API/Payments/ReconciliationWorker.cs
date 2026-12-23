using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Payments;

namespace WorkerMarketplace.API.Payments;

/// <summary>
/// Compares each ended day with the payment company's report (step 9.7, D-111). It wakes every few hours and runs
/// the days of the last week that are still to do, so a late report or a stopped server catches up by itself.
/// </summary>
internal sealed partial class ReconciliationWorker(
    IServiceScopeFactory scopes,
    IOptions<PaymentOptions> options,
    ILogger<ReconciliationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.ReconciliationEnabled)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromHours(options.Value.ReconciliationIntervalHours));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var service = scope.ServiceProvider.GetRequiredService<ReconciliationService>();
                foreach (var day in await service.DaysToRunAsync(options.Value.ReconciliationLookBackDays, stoppingToken)
                             .ConfigureAwait(false))
                {
                    await using var dayScope = scopes.CreateAsyncScope();
                    var summary = await dayScope.ServiceProvider.GetRequiredService<ReconciliationService>()
                        .RunAsync(day, stoppingToken).ConfigureAwait(false);
                    LogRan(day, summary.ReportReceived, summary.Exceptions);
                }
            }
            catch (PaymentGatewayUnavailableException error)
            {
                LogUnavailable(error.Message);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                LogFailed(error);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Reconciliation for {Day}: report received {Received}, {Exceptions} exceptions on that day")]
    private partial void LogRan(DateOnly day, bool received, int exceptions);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Reconciliation skipped: {Reason}; it will try again later")]
    private partial void LogUnavailable(string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "Reconciliation failed; it will try again later")]
    private partial void LogFailed(Exception error);
}
