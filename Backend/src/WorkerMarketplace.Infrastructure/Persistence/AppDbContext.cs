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

        // All times are UTC datetime2(3) (DATABASE_SCHEMA §1); values read back are marked as UTC.
        configurationBuilder.Properties<DateTime>().HaveColumnType("datetime2(3)").HaveConversion<UtcConverter>();
        configurationBuilder.Properties<DateTime?>().HaveColumnType("datetime2(3)").HaveConversion<NullableUtcConverter>();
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

            // Standard columns: CreatedAtUtc defaults to the server's UTC time.
            if (typeof(ICreationAudited).IsAssignableFrom(entity.ClrType))
            {
                entity.FindProperty(nameof(ICreationAudited.CreatedAtUtc))!.SetDefaultValueSql("SYSUTCDATETIME()");
            }
        }

        base.OnModelCreating(modelBuilder);
    }

    private sealed class UtcConverter() : ValueConverter<DateTime, DateTime>(
        v => v.Kind == DateTimeKind.Utc ? v : v.ToUniversalTime(),
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

    private sealed class NullableUtcConverter() : ValueConverter<DateTime?, DateTime?>(
        v => v.HasValue ? (v.Value.Kind == DateTimeKind.Utc ? v.Value : v.Value.ToUniversalTime()) : v,
        v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);
}
