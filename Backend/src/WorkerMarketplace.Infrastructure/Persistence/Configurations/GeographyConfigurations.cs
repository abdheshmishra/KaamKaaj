using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using WorkerMarketplace.Core.Geography;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations;

// Table mappings for schema "geo" (SCHEMA_TABLES §2). Rows are seeded later from a verified official list.

internal static class Geo
{
    public const string Schema = "geo";
}

internal sealed class ProvinceConfiguration : IEntityTypeConfiguration<Province>
{
    public void Configure(EntityTypeBuilder<Province> b)
    {
        b.ToTable("Provinces", Geo.Schema);
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.NameEn).HasMaxLength(100);
        b.Property(x => x.NameNe).HasMaxLength(100);
    }
}

internal sealed class DistrictConfiguration : IEntityTypeConfiguration<District>
{
    public void Configure(EntityTypeBuilder<District> b)
    {
        b.ToTable("Districts", Geo.Schema);
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasOne<Province>().WithMany().HasForeignKey(x => x.ProvinceId);
        b.Property(x => x.NameEn).HasMaxLength(100);
        b.Property(x => x.NameNe).HasMaxLength(100);
    }
}

internal sealed class MunicipalityConfiguration : IEntityTypeConfiguration<Municipality>
{
    public void Configure(EntityTypeBuilder<Municipality> b)
    {
        b.ToTable("Municipalities", Geo.Schema, t => t.HasEnumCheck<MunicipalityType>(nameof(Municipality.Type)));
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasOne<District>().WithMany().HasForeignKey(x => x.DistrictId);
        b.Property(x => x.NameEn).HasMaxLength(100);
        b.Property(x => x.NameNe).HasMaxLength(100);
        b.Property(x => x.Type).IsEnumText();
    }
}

internal sealed class WardConfiguration : IEntityTypeConfiguration<Ward>
{
    public void Configure(EntityTypeBuilder<Ward> b)
    {
        // Temporal table: SQL Server keeps every past version in geo.WardsHistory (DB-07).
        b.ToTable("Wards", Geo.Schema, t => t.IsTemporal(h =>
        {
            h.HasPeriodStart("ValidFromUtc");
            h.HasPeriodEnd("ValidToUtc");
            h.UseHistoryTable("WardsHistory", Geo.Schema);
        }));
        // SQL Server requires plain datetime2 for the period columns (the datetime2(3) convention doesn't apply).
        b.Property<DateTime>("ValidFromUtc").HasColumnType("datetime2").HasConversion((ValueConverter?)null);
        b.Property<DateTime>("ValidToUtc").HasColumnType("datetime2").HasConversion((ValueConverter?)null);
        b.HasKey(x => x.Id);
        b.HasOne<Municipality>().WithMany().HasForeignKey(x => x.MunicipalityId);
        b.HasIndex(x => new { x.MunicipalityId, x.WardNo }).IsUnique().HasDatabaseName("UX_Wards_MunicipalityId_WardNo");
    }
}
