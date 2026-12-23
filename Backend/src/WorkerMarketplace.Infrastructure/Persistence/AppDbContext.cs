using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Infrastructure.Persistence.Configurations.Bookings;
using WorkerMarketplace.Infrastructure.Persistence.Configurations.Trust;

namespace WorkerMarketplace.Infrastructure.Persistence;

/// <summary>
/// The single database context for the whole application. Table mappings
/// (<see cref="IEntityTypeConfiguration{TEntity}"/>) live in <c>Persistence/Configurations</c>, one folder per
/// feature, and are picked up automatically.
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IAppDbContext
{
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);

        // Every date-time column (CreatedAt, ApprovedAt, ...) is stored in Nepal time as datetime2(3).
        // In C# the same properties always hold UTC values; the converters switch between the two when reading and
        // saving. SQL Server's own history columns (ValidFromUtc / ValidToUtc on temporal tables) stay in UTC, as
        // SQL Server requires.
        configurationBuilder.Properties<DateTime>()
            .HaveColumnType("datetime2(3)")
            .HaveConversion<NepalTimeConverter>();
        configurationBuilder.Properties<DateTime?>()
            .HaveColumnType("datetime2(3)")
            .HaveConversion<NullableNepalTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        modelBuilder.HasSequence<long>(BookingTables.NumberSequence, BookingTables.Schema)
            .StartsAt(BookingTables.FirstNumber);
        modelBuilder.HasSequence<long>(TrustTables.CaseNumberSequence, TrustTables.Schema)
            .StartsAt(TrustTables.FirstCaseNumber);
        modelBuilder.HasSequence<long>(Configurations.Payments.PaymentTables.ReceiptNumberSequence,
                Configurations.Payments.PaymentTables.Schema)
            .StartsAt(Configurations.Payments.PaymentTables.FirstReceiptNumber);

        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            // No hard deletes of business records: deleting a parent never deletes children.
            foreach (var foreignKey in entity.GetForeignKeys())
            {
                foreignKey.DeleteBehavior = DeleteBehavior.Restrict;
            }

            // CreatedAt defaults to the current Nepal time.
            if (typeof(ICreationAudited).IsAssignableFrom(entity.ClrType))
            {
                entity.FindProperty(nameof(ICreationAudited.CreatedAt))!.SetDefaultValueSql(NepalTime.NowSql);
            }
        }

        base.OnModelCreating(modelBuilder);
    }

    private sealed class NepalTimeConverter() : ValueConverter<DateTime, DateTime>(
        value => NepalTime.FromUtc(value),
        value => NepalTime.ToUtc(value));

    private sealed class NullableNepalTimeConverter() : ValueConverter<DateTime?, DateTime?>(
        value => value.HasValue ? NepalTime.FromUtc(value.Value) : value,
        value => value.HasValue ? NepalTime.ToUtc(value.Value) : value);
}
