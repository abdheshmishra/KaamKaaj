using System.Globalization;
using Serilog;
using Serilog.Formatting.Compact;
using WorkerMarketplace.API.Bookings;
using WorkerMarketplace.API.Realtime;
using WorkerMarketplace.API.Foundation;
using WorkerMarketplace.API.Identity;
using WorkerMarketplace.Application;
using WorkerMarketplace.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

// Structured logging (Serilog). Settings come from appsettings*.json; OTPs, tokens and documents are never logged.
// Development: readable lines. Other environments: one JSON object per line for log tools.
builder.Services.AddSerilog((services, logger) =>
{
    logger
        .ReadFrom.Configuration(builder.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .Enrich.With<RequestPathRedactionEnricher>();

    if (builder.Environment.IsDevelopment())
    {
        logger.WriteTo.Console(
            outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {CorrelationId}{NewLine}{Exception}",
            formatProvider: CultureInfo.InvariantCulture);
    }
    else
    {
        logger.WriteTo.Console(new RenderedCompactJsonFormatter());
    }
});

builder.Services.AddApiFoundation(builder.Environment);
builder.Services.AddApplication(builder.Configuration);
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddApiAuthentication();
builder.Services.AddRealtime();
builder.Services.AddHostedService<BookingTimerWorker>();
builder.Services.AddHostedService<WorkerMarketplace.API.Notifications.OutboxWorker>();
builder.Services.AddHostedService<WorkerMarketplace.API.Payments.LedgerCheckWorker>();
builder.Services.AddHostedService<WorkerMarketplace.API.Trust.FraudRuleWorker>();
builder.Services.AddHostedService<WorkerMarketplace.API.Payments.ReconciliationWorker>();
builder.Services.AddHostedService<WorkerMarketplace.API.Operations.DataRetentionWorker>();

var app = builder.Build();

// Operator tasks from the command line (e.g. creating the very first admin) run and exit without serving HTTP.
if (args.Length > 0 && args[0] == SetupCommands.CreateFirstAdmin)
{
    return await SetupCommands.RunAsync(app, args).ConfigureAwait(false);
}

if (args.Length > 0 && args[0] == TestPushCommand.Name)
{
    return await TestPushCommand.RunAsync(app, args).ConfigureAwait(false);
}

if (args.Length > 0 && args[0] == WorkerMarketplace.API.Notifications.WhatsAppCommand.Name)
{
    return await WorkerMarketplace.API.Notifications.WhatsAppCommand.RunAsync(app, args).ConfigureAwait(false);
}

if (args.Length > 0 && args[0] == DevDataCommand.Name)
{
    return await DevDataCommand.RunAsync(app, args).ConfigureAwait(false);
}

if (args.Length > 0 && args[0] == WorkerMarketplace.API.Discovery.AreaImportCommand.Name)
{
    return await WorkerMarketplace.API.Discovery.AreaImportCommand.RunAsync(app, args).ConfigureAwait(false);
}

// Outside Development: refuse unsafe settings, log what is not set up yet (D-129).
ProductionSettingsCheck.EnsureSafe(app);

app.UseApiFoundation();
app.UseBundledWebsite();
app.MapRealtime();

await app.RunAsync().ConfigureAwait(false);
return 0;

/// <summary>Entry point; public so the API tests can start the app in memory.</summary>
public partial class Program;
