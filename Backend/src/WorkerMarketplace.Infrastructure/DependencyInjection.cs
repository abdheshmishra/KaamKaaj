using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Infrastructure.Persistence;
using WorkerMarketplace.Infrastructure.Services;

namespace WorkerMarketplace.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Name of the connection string. The real value lives in user-secrets / environment variables only.</summary>
    public const string ConnectionStringName = "WorkerMarketplace";

    /// <summary>SQL Server 2016 = compatibility level 130 (D-030), so EF Core never generates newer SQL.</summary>
    public const int SqlServerCompatibilityLevel = 130;

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IClock, SystemClock>();

        // A missing connection string does not stop the app from starting; /health/ready then reports Unhealthy.
        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        services.AddDbContext<AppDbContext>(options => options.UseSqlServer(connectionString, sql =>
        {
            sql.UseCompatibilityLevel(SqlServerCompatibilityLevel);
            sql.EnableRetryOnFailure(maxRetryCount: 3);
        }));

        services.AddHealthChecks()
            .AddCheck<DatabaseHealthCheck>("database", tags: [HealthTags.Ready]);

        return services;
    }
}

public static class HealthTags
{
    /// <summary>Checks that must pass before the API takes traffic (/health/ready).</summary>
    public const string Ready = "ready";
}
