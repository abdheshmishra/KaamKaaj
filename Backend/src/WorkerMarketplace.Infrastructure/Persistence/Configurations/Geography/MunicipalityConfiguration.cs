using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Geography;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Geography;

internal sealed class MunicipalityConfiguration : IEntityTypeConfiguration<Municipality>
{
    public void Configure(EntityTypeBuilder<Municipality> builder)
    {
        builder.ToTable("Municipalities", GeographyTables.Schema, t =>
            t.HasEnumCheck<MunicipalityType>(nameof(Municipality.Type)));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.HasOne<District>().WithMany().HasForeignKey(x => x.DistrictId);
        builder.Property(x => x.NameEn).HasMaxLength(100);
        builder.Property(x => x.NameNe).HasMaxLength(100);
        builder.Property(x => x.Type).IsEnumText();
    }
}
