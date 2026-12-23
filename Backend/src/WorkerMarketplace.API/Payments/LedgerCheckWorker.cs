using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Payments;

namespace WorkerMarketplace.API.Payments;

/// <summary>Runs the check of the books once a day (by default), logging any journal that does not balance.</summary>
internal sealed partial class LedgerCheckWorker(
    IServiceScopeFactory scopes,
    IOptions<PaymentOptions> options,
    ILogger<LedgerCheckWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.LedgerCheckEnabled)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromHours(options.Value.LedgerCheckIntervalHours));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var unbalanced = await scope.ServiceProvider.GetRequiredService<LedgerCheck>()
                    .FindUnbalancedJournalsAsync(stoppingToken).ConfigureAwait(false);
                LogChecked(unbalanced.Count);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                LogFailed(error);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Ledger check done: {Count} unbalanced journals")]
    private partial void LogChecked(int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "The ledger check failed; it will run again next time")]
    private partial void LogFailed(Exception error);
}
