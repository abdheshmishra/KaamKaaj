using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Files;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Catalog;

internal sealed class ServiceCategoryConfiguration : IEntityTypeConfiguration<ServiceCategory>
{
    public void Configure(EntityTypeBuilder<ServiceCategory> builder)
    {
        // A category can only be active once it has a Nepali name.
        CatalogTables.Temporal(builder, "ServiceCategories", t =>
            t.HasCheck(nameof(ServiceCategory.NameNe), "[IsActive] = 0 OR [NameNe] IS NOT NULL"));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PublicId).ValueGeneratedNever();
        builder.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_ServiceCategories_PublicId");
        builder.Property(x => x.NameEn).HasMaxLength(100);
        builder.Property(x => x.NameNe).HasMaxLength(100);
        builder.Property(x => x.DescriptionEn).HasMaxLength(500);
        builder.Property(x => x.DescriptionNe).HasMaxLength(500);
        builder.HasOne<StoredFile>().WithMany().HasForeignKey(x => x.IconFileId);
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasData(CatalogTables.SeedCategories.Select((category, index) => new ServiceCategory
        {
            Id = index + 1,
            PublicId = category.PublicId,
            NameEn = category.NameEn,
            SortOrder = index + 1,
            IsActive = false,
            CreatedAt = ModelHelpers.SeedTimeUtc,
        }));
    }
}
