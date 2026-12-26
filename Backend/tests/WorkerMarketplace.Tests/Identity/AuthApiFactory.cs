using System.Globalization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Serilog.Core;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Infrastructure;
using WorkerMarketplace.Infrastructure.Persistence;
using WorkerMarketplace.Tests.Api;

namespace WorkerMarketplace.Tests.Identity;

/// <summary>
/// The real API on a real (migrated) SQL Server database, inside ONE transaction that is rolled back when the test
/// ends — nothing is left in the database. Time, SMS and logs are replaced so tests can control and inspect them.
/// Only used when WM_TEST_DB is set.
/// </summary>
public sealed class AuthApiFactory : WebApplicationFactory<Program>
{
    private readonly string _connectionString;
    private readonly SqlConnection? _connection;
    private readonly SqlTransaction? _transaction;
    private bool _cleanedUp;

    public AuthApiFactory(string connectionString) : this(connectionString, committed: false)
    {
    }

    /// <summary>
    /// With <paramref name="committed"/> every request gets its own connection and its changes are kept, so requests
    /// can truly run at the same moment (race tests, D-124). Only for a throwaway database (<c>WM_RACE_DB</c>).
    /// </summary>
    public AuthApiFactory(string connectionString, bool committed)
    {
        _connectionString = connectionString;
        if (committed)
        {
            return;
        }

        _connection = new SqlConnection(connectionString);
        _connection.Open();
        _transaction = _connection.BeginTransaction();
    }

    public MutableClock Clock { get; } = new(DateTimeOffset.UtcNow);

    /// <summary>Uploaded test files go here and are deleted when the test ends.</summary>
    public string FileRoot { get; } =
        Path.Combine(Path.GetTempPath(), "wm-test-files", Guid.NewGuid().ToString("N"));

    public CapturingSms Sms { get; } = new();

    /// <summary>WhatsApp codes and booking messages are kept here; tests never reach Meta.</summary>
    public CapturingWhatsApp WhatsApp { get; } = new();

    /// <summary>Staff emails (set-up and reset links) are kept here.</summary>
    public CapturingEmail Email { get; } = new();

    /// <summary>Push messages are kept here; tests never reach Expo.</summary>
    public CapturingPush Push { get; } = new();

    public CapturingLogSink Logs { get; } = new();

    public HttpClient CreateHttpsClient() =>
        CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    /// <summary>Runs work directly against the same database transaction (for test setup).</summary>
    public async Task WithDbAsync(Func<AppDbContext, Task> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        using var scope = Services.CreateScope();
        await work(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    /// <summary>Reads one value directly from the same database transaction.</summary>
    public async Task<T> WithDbValueAsync<T>(Func<AppDbContext, Task<T>> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        using var scope = Services.CreateScope();
        return await work(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public static string RandomPhone() =>
        "98" + Random.Shared.NextInt64(10_000_000, 99_999_999).ToString(CultureInfo.InvariantCulture);

    /// <summary>Extra settings for one test class, over the defaults above. Set before the first request.</summary>
    public Dictionary<string, string?> Settings { get; } = [];

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Auth:SigningKey"] = TestKeys.SigningKey,
            ["Otp:HashKey"] = TestKeys.OtpHashKey,
            ["Files:LinkSigningKey"] = TestKeys.FileLinkKey,
            ["Files:LocalRoot"] = FileRoot,

            // Tests run the booking timers by hand, at the moment they choose.
            ["Bookings:TimersEnabled"] = "false",
            ["Notifications:WorkerEnabled"] = "false",
            ["Payments:LedgerCheckEnabled"] = "false",
            ["Payments:ReconciliationEnabled"] = "false",
            // Each test changes providers and rolls back: nothing may be reused between them (D-127).
            ["Discovery:BrowseCacheSeconds"] = "0",
            // A test-only key for payout account numbers (real keys live in user-secrets, never in Git).
            ["Payments:AccountKey"] = "MDEyMzQ1Njc4OWFiY2RlZjAxMjM0NTY3ODlhYmNkZWY=",
        }));
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(Settings));
        builder.ConfigureTestServices(services =>
        {
            services.AddControllers().AddApplicationPart(typeof(PolicyProbeController).Assembly);
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<AppDbContext>();
            services.AddScoped<AppDbContext>(CreateDbContextInTestTransaction);
            services.RemoveAll<IClock>();
            services.AddSingleton<IClock>(Clock);
            services.RemoveAll<ISmsSender>();
            services.AddSingleton<ISmsSender>(Sms);
            services.RemoveAll<IWhatsAppSender>();
            services.AddSingleton<IWhatsAppSender>(WhatsApp);
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(Email);
            services.RemoveAll<IPushSender>();
            services.AddSingleton<IPushSender>(Push);
            services.AddSingleton<ILogEventSink>(Logs);
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing || _cleanedUp)
        {
            return;
        }

        _cleanedUp = true;
        // The transaction may already be finished (e.g. a database error ended it); undo it if not.
        if (_transaction?.Connection is not null)
        {
            _transaction.Rollback();
        }

        _transaction?.Dispose();
        _connection?.Dispose();
        if (Directory.Exists(FileRoot))
        {
            Directory.Delete(FileRoot, recursive: true);
        }
    }

    /// <summary>
    /// Every database context in the test shares the one connection and its open transaction (or, in committed
    /// mode, opens its own).
    /// </summary>
    private AppDbContext CreateDbContextInTestTransaction(IServiceProvider provider)
    {
        if (_connection is null)
        {
            return new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlServer(_connectionString,
                    sql => sql.UseCompatibilityLevel(DependencyInjection.SqlServerCompatibilityLevel))
                .AddInterceptors(provider.GetRequiredService<AuditingInterceptor>())
                .Options);
        }

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(_connection,
                sql => sql.UseCompatibilityLevel(DependencyInjection.SqlServerCompatibilityLevel))
            .AddInterceptors(provider.GetRequiredService<AuditingInterceptor>())
            .Options;
        var db = new AppDbContext(options);
        db.Database.UseTransaction(_transaction);
        return db;
    }
}
