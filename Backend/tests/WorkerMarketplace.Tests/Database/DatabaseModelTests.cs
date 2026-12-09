using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using WorkerMarketplace.Infrastructure;
using WorkerMarketplace.Infrastructure.Persistence;

namespace WorkerMarketplace.Tests.Database;

/// <summary>
/// Checks the EF model follows the agreed database conventions (schemas, delete rules, time columns, checks).
/// No database needed.
/// </summary>
public sealed class DatabaseModelTests : IDisposable
{
    private readonly AppDbContext _db = new(new DbContextOptionsBuilder<AppDbContext>()
        .UseSqlServer("Data Source=(none);Initial Catalog=None",
            options => options.UseCompatibilityLevel(DependencyInjection.SqlServerCompatibilityLevel))
        .Options);

    private IModel Model => _db.GetService<IDesignTimeModel>().Model;

    public void Dispose() => _db.Dispose();

    [Fact]
    public void Every_table_is_in_a_module_schema()
    {
        string[] allowed = ["idn", "geo", "cus", "cat", "prv", "bkg", "pay", "com", "trs", "fil", "ops"];

        var entities = Model.GetEntityTypes();

        Assert.All(entities, entity => Assert.Contains(entity.GetSchema(), allowed));
    }

    [Fact]
    public void Deleting_a_parent_never_deletes_children()
    {
        var foreignKeys = Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()).ToList();

        Assert.NotEmpty(foreignKeys);
        Assert.All(foreignKeys, fk => Assert.Equal(DeleteBehavior.Restrict, fk.DeleteBehavior));
    }

    [Fact]
    public void All_times_are_datetime2_with_milliseconds()
    {
        var timeColumns = Model.GetEntityTypes()
            .SelectMany(e => e.GetProperties())
            .Where(p => (p.ClrType == typeof(DateTime) || p.ClrType == typeof(DateTime?)) && !p.IsShadowProperty())
            .ToList();

        Assert.NotEmpty(timeColumns);
        Assert.All(timeColumns, p => Assert.Equal("datetime2(3)", p.GetColumnType()));
    }

    [Fact]
    public void Every_status_or_type_column_has_a_check_constraint()
    {
        foreach (var entity in Model.GetEntityTypes())
        {
            var checks = entity.GetCheckConstraints().Select(c => c.Sql).ToList();
            var enumTextColumns = entity.GetProperties().Where(p => p.ClrType.IsEnum
                && p.GetValueConverter() != null
                && p.GetProviderClrType() == typeof(string));
            foreach (var property in enumTextColumns)
            {
                var expectedCheck = $"[{property.GetColumnName()}] IN (";
                Assert.True(checks.Any(sql => sql.Contains(expectedCheck, StringComparison.Ordinal)),
                    $"{entity.GetTableName()}.{property.GetColumnName()} has no CHECK constraint");
                Assert.Equal("varchar(30)", property.GetColumnType());
            }
        }
    }

    [Fact]
    public void Append_only_lists_match_the_table_columns_exactly()
    {
        foreach (var definition in AppendOnlyTables.All)
        {
            var entity = Model.GetEntityTypes().Single(e =>
                e.GetSchema() == definition.Schema && e.GetTableName() == definition.Table);
            // Columns worked out by the database (e.g. QuoteItems.Amount) can never be written, so aren't listed.
            var columns = entity.GetProperties().Where(p => p.GetComputedColumnSql() is null)
                .Select(p => p.GetColumnName()).Order().ToList();
            var listed = definition.ProtectedColumns.Concat(definition.ChangeableColumns).Order().ToList();

            Assert.Equal(columns, listed);
            Assert.Empty(definition.ProtectedColumns.Intersect(definition.ChangeableColumns));
            Assert.DoesNotContain(columns, c => c is "UpdatedAt" or "UpdatedByUserId");
            // EF must know about the trigger, otherwise its INSERT/UPDATE SQL fails on SQL Server.
            Assert.Contains(entity.GetDeclaredTriggers(), t => t.GetDatabaseName() == definition.TriggerName);
        }
    }

    [Fact]
    public void Migrations_create_exactly_the_triggers_defined_in_code()
    {
        var script = _db.GetService<IMigrator>().GenerateScript();

        foreach (var definition in AppendOnlyTables.All)
        {
            var expected = AppendOnlyTables.CreateTriggerSql(definition).Replace("'", "''", StringComparison.Ordinal);

            Assert.Contains(Normalise(expected), Normalise(script), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Roles_and_permissions_are_seeded()
    {
        var roles = Model.FindEntityType(typeof(Core.Identity.Role))!.GetSeedData();
        var permissions = Model.FindEntityType(typeof(Core.Identity.Permission))!.GetSeedData();

        Assert.Equal(6, roles.Count());
        Assert.Equal(25, permissions.Count());
    }

    [Fact]
    public void Stored_time_columns_have_no_Utc_ending_because_they_hold_Nepal_time()
    {
        var utcNamed = Model.GetEntityTypes().SelectMany(e => e.GetProperties())
            .Where(p => !p.IsShadowProperty() && p.GetColumnName().EndsWith("Utc", StringComparison.Ordinal))
            .Select(p => p.DeclaringType.DisplayName() + "." + p.GetColumnName())
            .ToList();
        var userCreatedAt = Model.FindEntityType(typeof(Core.Identity.User))!.FindProperty("CreatedAt")!;

        Assert.Empty(utcNamed);
        Assert.Equal("CreatedAt", userCreatedAt.GetColumnName());
        Assert.Equal("DATEADD(MINUTE, 345, SYSUTCDATETIME())", userCreatedAt.GetDefaultValueSql());
    }

    [Theory]
    [InlineData("2026-12-01T06:30:00Z", "2026-12-01T12:15:00")]
    [InlineData("2026-12-31T20:00:00Z", "2027-01-01T01:45:00")]
    public void Nepal_time_is_UTC_plus_5_45(string utcText, string nepalText)
    {
        var utcTime = DateTime.Parse(utcText, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal);
        var nepalTime = DateTime.Parse(nepalText, CultureInfo.InvariantCulture);

        var convertedToNepal = NepalTime.FromUtc(utcTime);
        var convertedToUtc = NepalTime.ToUtc(nepalTime);

        Assert.Equal(nepalTime, convertedToNepal);
        Assert.Equal(utcTime, convertedToUtc);
    }

    [Fact]
    public void Wards_keep_history()
    {
        var ward = Model.FindEntityType(typeof(Core.Geography.Ward))!;

        Assert.True(ward.IsTemporal());
        Assert.Equal("WardsHistory", ward.GetHistoryTableName());
    }

    private static string Normalise(string sql) =>
        string.Join("\n", sql.Replace("\r", "", StringComparison.Ordinal).Split('\n').Select(l => l.Trim())
            .Where(l => l.Length > 0));
}
