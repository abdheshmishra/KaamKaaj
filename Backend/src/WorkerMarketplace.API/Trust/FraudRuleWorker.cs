using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Trust;

namespace WorkerMarketplace.API.Trust;

/// <summary>
/// Runs the automatic fraud rules every 15 minutes (FR-TRS-004, D-118). They only raise flags for staff; switched off
/// with the booking timers (tests, tools).
/// </summary>
internal sealed partial class FraudRuleWorker(
    IServiceScopeFactory scopes,
    IOptions<BookingOptions> options,
    ILogger<FraudRuleWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.TimersEnabled)
        {
            return;
        }

        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var run = await scope.ServiceProvider.GetRequiredService<FraudRules>().RunAsync(stoppingToken)
                    .ConfigureAwait(false);
                if (run.Total > 0)
                {
                    LogRaised(run.ManyCancellations, run.CashMismatches, run.OtpFailures);
                }
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                LogFailed(error);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Fraud rules raised flags: {Cancellations} cancellations, {Mismatches} cash mismatches, {Otp} sign-in codes")]
    private partial void LogRaised(int cancellations, int mismatches, int otp);

    [LoggerMessage(Level = LogLevel.Error, Message = "The fraud rules failed; they will run again next time")]
    private partial void LogFailed(Exception error);
}
