using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Infrastructure;
using WorkerMarketplace.Infrastructure.Persistence;

namespace WorkerMarketplace.Tests.Database;

/// <summary>
/// Runs only when the environment variable <c>WM_TEST_DB</c> holds a connection string to a migrated database.
/// Everything happens inside a transaction that is rolled back, so no data is left behind.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class DevDatabaseTests
{
    private static string? ConnectionString => DatabaseFactAttribute.ConnectionString;

    [DatabaseFact]
    public async Task App_can_save_and_update_identity_rows_on_the_real_server()
    {
        var clock = new FixedClock(new DateTimeOffset(2026, 12, 1, 6, 30, 0, TimeSpan.Zero));
        await using var db = CreateContext(clock);
        await using var transaction = await db.Database.BeginTransactionAsync();

        var user = new User { PhoneNumber = "+9779800000099", Status = UserStatus.Active };
        db.Add(user);
        await db.SaveChangesAsync();

        var otp = new OtpRequest
        {
            PhoneNumber = user.PhoneNumber, UserId = user.Id, Purpose = OtpPurpose.Login,
            CodeHash = new byte[32], ExpiresAtUtc = clock.UtcNow.UtcDateTime.AddMinutes(5),
        };
        db.Add(otp);
        await db.SaveChangesAsync();

        // Standard columns and concurrency token are filled.
        Assert.Equal(clock.UtcNow.UtcDateTime, user.CreatedAtUtc);
        Assert.NotEmpty(user.RowVersion);

        // Allowed change on an append-only table works through EF (trigger declared, no OUTPUT clause problem).
        otp.AttemptCount = 1;
        await db.SaveChangesAsync();

        // Ordinary update stamps UpdatedAtUtc.
        user.FullName = "Test User";
        await db.SaveChangesAsync();
        Assert.Equal(clock.UtcNow.UtcDateTime, user.UpdatedAtUtc);

        // Protected change is refused by the database.
        otp.CodeHash = new byte[32].Select(_ => (byte)1).ToArray();
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Contains("append-only", error.InnerException?.Message, StringComparison.Ordinal);

        await transaction.RollbackAsync();
    }

    [DatabaseFact]
    public async Task Times_are_stored_in_Nepal_time_and_read_back_as_UTC()
    {
        var utcNow = new DateTimeOffset(2026, 12, 1, 6, 30, 0, TimeSpan.Zero);
        await using var db = CreateContext(new FixedClock(utcNow));
        await using var transaction = await db.Database.BeginTransactionAsync();
        var user = new User { PhoneNumber = "+9779800000098", Status = UserStatus.Active };
        db.Add(user);
        await db.SaveChangesAsync();

        // In the database: 06:30 UTC is 12:15 Nepal time (D-048).
        var stored = await db.Database.SqlQuery<DateTime>($"SELECT [CreatedAt] AS [Value] FROM [idn].[Users] WHERE [Id] = {user.Id}").SingleAsync();
        Assert.Equal(new DateTime(2026, 12, 1, 12, 15, 0), stored);

        // In code: still UTC.
        db.ChangeTracker.Clear();
        var reloaded = await db.Set<User>().AsNoTracking().SingleAsync(u => u.Id == user.Id);
        Assert.Equal(utcNow.UtcDateTime, reloaded.CreatedAtUtc);
        Assert.Equal(DateTimeKind.Utc, reloaded.CreatedAtUtc.Kind);

        // Comparisons in queries use the same conversion.
        Assert.True(await db.Set<User>().AnyAsync(u => u.Id == user.Id && u.CreatedAtUtc == utcNow.UtcDateTime));
        await transaction.RollbackAsync();
    }

    [DatabaseFact]
    public async Task Times_read_back_as_utc()
    {
        await using var db = CreateContext(new FixedClock(DateTimeOffset.UtcNow));
        var seeded = await db.Set<Permission>().AsNoTracking().FirstAsync();
        Assert.Equal(DateTimeKind.Utc, seeded.CreatedAtUtc.Kind);
    }

    private static AppDbContext CreateContext(IClock clock) =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(ConnectionString, o => o.UseCompatibilityLevel(DependencyInjection.SqlServerCompatibilityLevel))
            .AddInterceptors(new AuditingInterceptor(clock, new NobodySignedIn()))
            .Options);

    private sealed class FixedClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow => now;
    }

    private sealed class NobodySignedIn : ICurrentUser
    {
        public long? UserId => null;

        public string? Role => null;
    }
}
