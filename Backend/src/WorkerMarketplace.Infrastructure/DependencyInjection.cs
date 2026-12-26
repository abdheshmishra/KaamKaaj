using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Files;
using WorkerMarketplace.Infrastructure.Files;
using WorkerMarketplace.Infrastructure.Persistence;
using WorkerMarketplace.Infrastructure.Services;
using WorkerMarketplace.Infrastructure.Push;
using WorkerMarketplace.Infrastructure.Email;
using WorkerMarketplace.Infrastructure.Sms;
using WorkerMarketplace.Infrastructure.WhatsApp;

namespace WorkerMarketplace.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Name of the connection string. The real value lives in user-secrets or environment variables only.
    /// </summary>
    public const string ConnectionStringName = "WorkerMarketplace";

    /// <summary>
    /// SQL Server 2016 is compatibility level 130. Pinning it stops EF Core from generating SQL that the
    /// production server does not understand.
    /// </summary>
    public const int SqlServerCompatibilityLevel = 130;

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IClock, SystemClock>();
        services.TryAddScoped<ICurrentUser, NoCurrentUser>();
        services.TryAddScoped<IRequestContext, NoRequestContext>();
        services.TryAddSingleton<IUserAccessNotifier, NoAccessNotifier>();
        services.AddScoped<AuditingInterceptor>();

        // A missing connection string does not stop the app from starting; /health/ready then reports Unhealthy.
        // It is read from the final configuration when first needed, so test/environment overrides always win.
        services.AddDbContext<AppDbContext>((provider, options) =>
        {
            var connectionString = provider.GetRequiredService<IConfiguration>()
                .GetConnectionString(ConnectionStringName);

            options.UseSqlServer(connectionString, sql =>
            {
                sql.UseCompatibilityLevel(SqlServerCompatibilityLevel);
                sql.EnableRetryOnFailure(maxRetryCount: 3);
            });
            options.AddInterceptors(provider.GetRequiredService<AuditingInterceptor>());
        });

        services.AddScoped<IAppDbContext>(provider => provider.GetRequiredService<AppDbContext>());
        services.AddScoped<IBookingCalendar, BookingCalendar>();
        services.AddScoped<ICaseNumbers, CaseNumbers>();
        services.AddScoped<ILedgerAccounts, LedgerAccounts>();
        services.AddScoped<IReceiptNumbers, ReceiptNumbers>();

        // The only payment company until the owner chooses eSewa or Khalti (OD-03b); it works only in Development.
        services.AddSingleton<Payments.TestPaymentGateway>();
        services.AddSingleton<IAccountNumberProtector, Payments.AccountNumberProtector>();
        services.AddSingleton<IPaymentGateway>(provider => provider.GetRequiredService<Payments.TestPaymentGateway>());

        services.AddOptions<SmsOptions>().Bind(configuration.GetSection(SmsOptions.Section));
        services.AddSingleton<ISmsSender>(provider =>
            provider.GetRequiredService<IOptions<SmsOptions>>().Value.Provider switch
            {
                "DevFile" => ActivatorUtilities.CreateInstance<DevFileSmsSender>(provider),
                _ => new UnconfiguredSmsSender(),
            });

        services.AddOptions<WhatsAppOptions>().Bind(configuration.GetSection(WhatsAppOptions.Section));
        services.AddHttpClient<WhatsAppCloudApi>(client => client.Timeout = TimeSpan.FromSeconds(15));
        services.AddTransient<IWhatsAppSender>(provider =>
            provider.GetRequiredService<IOptions<WhatsAppOptions>>().Value.Provider switch
            {
                "CloudApi" => provider.GetRequiredService<WhatsAppCloudApi>(),
                "DevFile" => new DevFileWhatsAppSender(ActivatorUtilities.CreateInstance<DevFileSmsSender>(provider)),
                _ => new UnconfiguredWhatsAppSender(),
            });

        services.AddOptions<EmailOptions>().Bind(configuration.GetSection(EmailOptions.Section));
        services.AddSingleton<IEmailSender>(provider =>
            provider.GetRequiredService<IOptions<EmailOptions>>().Value.Provider switch
            {
                "DevFile" => ActivatorUtilities.CreateInstance<DevFileEmailSender>(provider),
                _ => new UnconfiguredEmailSender(),
            });

        services.AddOptions<PushOptions>().Bind(configuration.GetSection(PushOptions.Section));
        services.AddHttpClient<IPushSender, ExpoPushSender>(client => client.Timeout = TimeSpan.FromSeconds(15));

        services.AddSingleton<IFileStorage, LocalFileStorage>();
        services.AddSingleton<IFileScanner>(provider =>
            provider.GetRequiredService<IOptions<FilesOptions>>().Value.Scanner switch
            {
                "DevSignature" => new DevSignatureScanner(),
                _ => new NoScanner(),
            });

        services.AddHealthChecks()
            .AddCheck<DatabaseHealthCheck>("database", tags: [HealthTags.Ready]);

        return services;
    }
}
