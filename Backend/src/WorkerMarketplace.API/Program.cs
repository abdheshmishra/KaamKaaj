using System.Globalization;
using Serilog;
using Serilog.Formatting.Compact;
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
        .Enrich.FromLogContext();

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

var app = builder.Build();

app.UseApiFoundation();

await app.RunAsync().ConfigureAwait(false);

/// <summary>Entry point; public so the API tests can start the app in memory.</summary>
public partial class Program;
