using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Serilog.Core;
using Serilog.Events;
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
public sealed partial class AuthApiFactory : WebApplicationFactory<Program>
{
    private readonly SqlConnection _connection;
    private readonly SqlTransaction _transaction;
    private bool _cleanedUp;

    public AuthApiFactory(string connectionString)
    {
        _connection = new SqlConnection(connectionString);
        _connection.Open();
        _transaction = _connection.BeginTransaction();
    }

    public MutableClock Clock { get; } = new(DateTimeOffset.UtcNow);

    /// <summary>Uploaded test files go here and are deleted when the test ends.</summary>
    public string FileRoot { get; } = Path.Combine(Path.GetTempPath(), "wm-test-files", Guid.NewGuid().ToString("N"));
    public CapturingSms Sms { get; } = new();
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

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Auth:SigningKey"] = TestKeys.SigningKey,
            ["Otp:HashKey"] = TestKeys.OtpHashKey,
            ["Files:LinkSigningKey"] = TestKeys.FileLinkKey,
            ["Files:LocalRoot"] = FileRoot,
        }));
        builder.ConfigureTestServices(services =>
        {
            services.AddControllers().AddApplicationPart(typeof(PolicyProbeController).Assembly);
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<AppDbContext>();
            services.AddScoped(provider =>
            {
                var options = new DbContextOptionsBuilder<AppDbContext>()
                    .UseSqlServer(_connection, o => o.UseCompatibilityLevel(DependencyInjection.SqlServerCompatibilityLevel))
                    .AddInterceptors(provider.GetRequiredService<AuditingInterceptor>())
                    .Options;
                var db = new AppDbContext(options);
                db.Database.UseTransaction(_transaction);
                return db;
            });
            services.RemoveAll<IClock>();
            services.AddSingleton<IClock>(Clock);
            services.RemoveAll<ISmsSender>();
            services.AddSingleton<ISmsSender>(Sms);
            services.AddSingleton<ILogEventSink>(Logs);
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && !_cleanedUp)
        {
            _cleanedUp = true;
            // The transaction may already be finished (e.g. a database error ended it); undo it if not.
            if (_transaction.Connection is not null)
            {
                _transaction.Rollback();
            }

            _transaction.Dispose();
            _connection.Dispose();
            if (Directory.Exists(FileRoot))
            {
                Directory.Delete(FileRoot, recursive: true);
            }
        }
    }

    public static string RandomPhone() =>
        "98" + Random.Shared.NextInt64(10_000_000, 99_999_999).ToString(System.Globalization.CultureInfo.InvariantCulture);

    public sealed class MutableClock(DateTimeOffset start) : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = start;
        public void Advance(TimeSpan by) => UtcNow += by;
    }

    public sealed partial class CapturingSms : ISmsSender
    {
        private readonly ConcurrentQueue<(string Phone, string Message)> _messages = new();

        public IEnumerable<string> AllText => _messages.Select(m => m.Message);

        public Task SendAsync(string phoneNumberE164, string message, CancellationToken cancellationToken)
        {
            _messages.Enqueue((phoneNumberE164, message));
            return Task.CompletedTask;
        }

        public string LastCodeFor(string phone10Digits) =>
            CodePattern().Match(_messages.Last(m => m.Phone == "+977" + phone10Digits).Message).Value;

        [GeneratedRegex("[0-9]{6}")]
        private static partial Regex CodePattern();
    }

    public sealed class CapturingLogSink : ILogEventSink
    {
        private readonly ConcurrentQueue<string> _lines = new();

        public IEnumerable<string> Lines => _lines;

        public void Emit(LogEvent logEvent)
        {
            ArgumentNullException.ThrowIfNull(logEvent);
            _lines.Enqueue(logEvent.RenderMessage(System.Globalization.CultureInfo.InvariantCulture) + " "
                + string.Join(" ", logEvent.Properties.Select(p => p.Value.ToString())));
        }
    }
}
