using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace WorkerMarketplace.Infrastructure.Persistence;

/// <summary>Readiness check: can the API open a connection to the database?</summary>
internal sealed class DatabaseHealthCheck(AppDbContext dbContext) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await dbContext.Database.CanConnectAsync(cancellationToken).ConfigureAwait(false)
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy("Database not reachable.");
        }
#pragma warning disable CA1031 // A failed check must report Unhealthy, never throw.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            // The exception goes to the logs only; the HTTP response never shows it.
            return HealthCheckResult.Unhealthy("Database not reachable.", exception);
        }
    }
}
