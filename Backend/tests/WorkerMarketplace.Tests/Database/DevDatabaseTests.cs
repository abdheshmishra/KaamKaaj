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
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 1, 6, 30, 0, TimeSpan.Zero);

    private static string? ConnectionString => DatabaseFactAttribute.ConnectionString;

    [DatabaseFact]
    public async Task Saving_and_updating_a_row_fills_the_standard_columns()
    {
        var clock = new FixedClock(FixedNow);
        await using var db = CreateContext(clock);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var user = new User { PhoneNumber = "+9779800000099", Status = UserStatus.Active };

        db.Add(user);
        await db.SaveChangesAsync();
        var createdAt = user.CreatedAt;
        var rowVersion = user.RowVersion;
        user.FullName = "Test User";
        await db.SaveChangesAsync();

        Assert.Equal(clock.UtcNow.UtcDateTime, createdAt);
        Assert.NotEmpty(rowVersion);
        Assert.Equal(clock.UtcNow.UtcDateTime, user.UpdatedAt);

        await transaction.RollbackAsync();
    }

    [DatabaseFact]
    public async Task Append_only_row_accepts_allowed_changes_but_refuses_protected_ones()
    {
        var clock = new FixedClock(FixedNow);
        await using var db = CreateContext(clock);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var user = new User { PhoneNumber = "+9779800000097", Status = UserStatus.Active };
        db.Add(user);
        await db.SaveChangesAsync();
        var otp = new OtpRequest
        {
            PhoneNumber = user.PhoneNumber, UserId = user.Id, Purpose = OtpPurpose.Login,
            CodeHash = new byte[32], ExpiresAt = clock.UtcNow.UtcDateTime.AddMinutes(5),
        };
        db.Add(otp);
        await db.SaveChangesAsync();

        // An allowed change works through EF: the trigger is declared, so EF avoids SQL the trigger would break.
        otp.AttemptCount = 1;
        await db.SaveChangesAsync();

        // A protected change is refused by the database itself.
        otp.CodeHash = new byte[32].Select(_ => (byte)1).ToArray();
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());

        Assert.Contains("append-only", error.InnerException?.Message, StringComparison.Ordinal);

        await transaction.RollbackAsync();
    }

    [DatabaseFact]
    public async Task Times_are_stored_in_Nepal_time_and_read_back_as_UTC()
    {
        await using var db = CreateContext(new FixedClock(FixedNow));
        await using var transaction = await db.Database.BeginTransactionAsync();
        var user = new User { PhoneNumber = "+9779800000098", Status = UserStatus.Active };
        db.Add(user);
        await db.SaveChangesAsync();

        var stored = await db.Database
            .SqlQuery<DateTime>($"SELECT [CreatedAt] AS [Value] FROM [idn].[Users] WHERE [Id] = {user.Id}")
            .SingleAsync();
        db.ChangeTracker.Clear();
        var reloaded = await db.Set<User>().AsNoTracking().SingleAsync(u => u.Id == user.Id);
        var foundByUtcTime = await db.Set<User>()
            .AnyAsync(u => u.Id == user.Id && u.CreatedAt == FixedNow.UtcDateTime);

        // In the database: 06:30 UTC is 12:15 Nepal time.
        Assert.Equal(new DateTime(2026, 12, 1, 12, 15, 0), stored);
        // In code: still UTC.
        Assert.Equal(FixedNow.UtcDateTime, reloaded.CreatedAt);
        Assert.Equal(DateTimeKind.Utc, reloaded.CreatedAt.Kind);
        // Comparisons in queries use the same conversion.
        Assert.True(foundByUtcTime);

        await transaction.RollbackAsync();
    }

    [DatabaseFact]
    public async Task Seeded_rows_read_back_as_UTC()
    {
        await using var db = CreateContext(new FixedClock(DateTimeOffset.UtcNow));

        var seeded = await db.Set<Permission>().AsNoTracking().FirstAsync();

        Assert.Equal(DateTimeKind.Utc, seeded.CreatedAt.Kind);
    }

    private static AppDbContext CreateContext(IClock clock) =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(ConnectionString,
                options => options.UseCompatibilityLevel(DependencyInjection.SqlServerCompatibilityLevel))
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
