using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Geography;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Geography;

internal sealed class DistrictConfiguration : IEntityTypeConfiguration<District>
{
    public void Configure(EntityTypeBuilder<District> builder)
    {
        builder.ToTable("Districts", GeographyTables.Schema);
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.HasOne<Province>().WithMany().HasForeignKey(x => x.ProvinceId);
        builder.Property(x => x.NameEn).HasMaxLength(100);
        builder.Property(x => x.NameNe).HasMaxLength(100);
    }
}
