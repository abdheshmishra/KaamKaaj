using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Infrastructure.Persistence;
using WorkerMarketplace.Infrastructure.Services;
using WorkerMarketplace.Infrastructure.Sms;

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
        services.TryAddScoped<ICurrentUser, NoCurrentUser>();
        services.TryAddScoped<IRequestContext, NoRequestContext>();
        services.TryAddScoped<IProviderAccess, NoProviderData>();
        services.TryAddSingleton<IUserAccessNotifier, NoAccessNotifier>();
        services.AddScoped<AuditingInterceptor>();

        // A missing connection string does not stop the app from starting; /health/ready then reports Unhealthy.
        // It is read from the final configuration when first needed, so test/environment overrides always win.
        services.AddDbContext<AppDbContext>((provider, options) => options
            .UseSqlServer(provider.GetRequiredService<IConfiguration>().GetConnectionString(ConnectionStringName), sql =>
            {
                sql.UseCompatibilityLevel(SqlServerCompatibilityLevel);
                sql.EnableRetryOnFailure(maxRetryCount: 3);
            })
            .AddInterceptors(provider.GetRequiredService<AuditingInterceptor>()));

        services.AddScoped<IAppDbContext>(provider => provider.GetRequiredService<AppDbContext>());

        services.AddOptions<SmsOptions>().Bind(configuration.GetSection(SmsOptions.Section));
        services.AddSingleton<ISmsSender>(provider =>
            provider.GetRequiredService<IOptions<SmsOptions>>().Value.Provider switch
            {
                "DevFile" => ActivatorUtilities.CreateInstance<DevFileSmsSender>(provider),
                _ => new UnconfiguredSmsSender(),
            });

        services.AddSingleton<Application.Files.IFileStorage, Files.LocalFileStorage>();
        services.AddSingleton<Application.Files.IFileScanner>(provider =>
            provider.GetRequiredService<IOptions<Application.Files.FilesOptions>>().Value.Scanner switch
            {
                "DevSignature" => new Files.DevSignatureScanner(),
                _ => new Files.NoScanner(),
            });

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
