using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Infrastructure.Persistence;

/// <summary>
/// The single database context for the modular monolith. Each module keeps its table mappings
/// (<see cref="IEntityTypeConfiguration{TEntity}"/>) in <c>Persistence/Configurations</c>; they are picked up
/// automatically (DATABASE_SCHEMA §8).
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IAppDbContext
{
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);

        // Stored times are Nepal time, datetime2(3) (D-048). Code works in UTC; conversion happens here, at the boundary.
        configurationBuilder.Properties<DateTime>().HaveColumnType("datetime2(3)").HaveConversion<NepalTimeConverter>();
        configurationBuilder.Properties<DateTime?>().HaveColumnType("datetime2(3)").HaveConversion<NullableNepalTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            // No hard deletes of business records: deleting a parent never deletes children.
            foreach (var foreignKey in entity.GetForeignKeys())
            {
                foreignKey.DeleteBehavior = DeleteBehavior.Restrict;
            }

            // Standard columns: CreatedAt defaults to the current Nepal time.
            if (typeof(ICreationAudited).IsAssignableFrom(entity.ClrType))
            {
                entity.FindProperty(nameof(ICreationAudited.CreatedAtUtc))!.SetDefaultValueSql(NepalTime.NowSql);
            }

            // Columns hold Nepal time, so their names drop the "Utc" ending (CreatedAtUtc → CreatedAt). SQL Server's own
            // history columns (ValidFromUtc/ValidToUtc, hidden shadow properties) stay UTC by SQL Server's rule.
            foreach (var property in entity.GetProperties().Where(p => !p.IsShadowProperty()
                         && (p.ClrType == typeof(DateTime) || p.ClrType == typeof(DateTime?)) && p.Name.EndsWith("Utc", StringComparison.Ordinal)))
            {
                property.SetColumnName(property.Name[..^3]);
            }
        }

        base.OnModelCreating(modelBuilder);
    }

    private sealed class NepalTimeConverter() : ValueConverter<DateTime, DateTime>(
        v => NepalTime.FromUtc(v),
        v => NepalTime.ToUtc(v));

    private sealed class NullableNepalTimeConverter() : ValueConverter<DateTime?, DateTime?>(
        v => v.HasValue ? NepalTime.FromUtc(v.Value) : v,
        v => v.HasValue ? NepalTime.ToUtc(v.Value) : v);
}

/// <summary>
/// Nepal Standard Time is a fixed UTC+05:45 (no daylight saving). The database stores Nepal time (D-048); code and the API
/// use UTC.
/// </summary>
public static class NepalTime
{
    public static readonly TimeSpan Offset = new(5, 45, 0);

    /// <summary>SQL default for "now" in Nepal time.</summary>
    public const string NowSql = "DATEADD(MINUTE, 345, SYSUTCDATETIME())";

    public static DateTime FromUtc(DateTime utc) =>
        DateTime.SpecifyKind((utc.Kind == DateTimeKind.Utc ? utc : utc.ToUniversalTime()) + Offset, DateTimeKind.Unspecified);

    public static DateTime ToUtc(DateTime nepal) => DateTime.SpecifyKind(nepal - Offset, DateTimeKind.Utc);
}
