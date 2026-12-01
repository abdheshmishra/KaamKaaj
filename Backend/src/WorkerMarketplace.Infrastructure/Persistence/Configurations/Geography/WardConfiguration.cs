using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using WorkerMarketplace.Core.Geography;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Geography;

internal sealed class WardConfiguration : IEntityTypeConfiguration<Ward>
{
    public void Configure(EntityTypeBuilder<Ward> builder)
    {
        // Temporal table: SQL Server keeps every past version in geo.WardsHistory.
        builder.ToTable("Wards", GeographyTables.Schema, t => t.IsTemporal(h =>
        {
            h.HasPeriodStart("ValidFromUtc");
            h.HasPeriodEnd("ValidToUtc");
            h.UseHistoryTable("WardsHistory", GeographyTables.Schema);
        }));
        // SQL Server requires plain datetime2 for the period columns (the datetime2(3) convention doesn't apply).
        builder.Property<DateTime>("ValidFromUtc").HasColumnType("datetime2").HasConversion((ValueConverter?)null);
        builder.Property<DateTime>("ValidToUtc").HasColumnType("datetime2").HasConversion((ValueConverter?)null);
        builder.HasKey(x => x.Id);
        builder.HasOne<Municipality>().WithMany().HasForeignKey(x => x.MunicipalityId);
        builder.HasIndex(x => new { x.MunicipalityId, x.WardNo })
            .IsUnique()
            .HasDatabaseName("UX_Wards_MunicipalityId_WardNo");
    }
}
