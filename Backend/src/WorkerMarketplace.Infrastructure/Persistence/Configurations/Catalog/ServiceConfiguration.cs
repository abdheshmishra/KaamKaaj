using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Catalog;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Catalog;

internal sealed class ServiceConfiguration : IEntityTypeConfiguration<Service>
{
    public void Configure(EntityTypeBuilder<Service> builder)
    {
        CatalogTables.Temporal(builder, "Services", t =>
        {
            t.HasEnumCheck<BookingMode>(nameof(Service.BookingMode));
            t.HasEnumCheck<PriceBasis>(nameof(Service.PriceBasis), nullable: true);

            // A service can only be active once it has a Nepali name.
            t.HasCheck(nameof(Service.NameNe), "[IsActive] = 0 OR [NameNe] IS NOT NULL");

            t.HasCheckConstraint(
                "CK_Services_PriceRange",
                "[MinPrice] IS NULL OR [MaxPrice] IS NULL OR [MinPrice] <= [MaxPrice]");

            // An active fixed-price service must have a price basis and a price range.
            t.HasCheckConstraint(
                "CK_Services_ActiveNeedsRange",
                "[IsActive] = 0 OR [BookingMode] = 'Quotation' OR "
                + "([PriceBasis] IS NOT NULL AND [MinPrice] IS NOT NULL AND [MaxPrice] IS NOT NULL)");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PublicId).ValueGeneratedNever();
        builder.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_Services_PublicId");
        builder.HasOne<ServiceCategory>().WithMany().HasForeignKey(x => x.CategoryId);
        builder.Property(x => x.NameEn).HasMaxLength(100);
        builder.Property(x => x.NameNe).HasMaxLength(100);
        builder.Property(x => x.DescriptionEn).HasMaxLength(500);
        builder.Property(x => x.DescriptionNe).HasMaxLength(500);
        builder.Property(x => x.BookingMode).IsEnumText();
        builder.Property(x => x.PriceBasis).HasConversion<string>().HasMaxLength(30).IsUnicode(false);
        builder.Property(x => x.UnitNameEn).HasMaxLength(30);
        builder.Property(x => x.UnitNameNe).HasMaxLength(30);
        builder.Property(x => x.MinHours).HasPrecision(5, 2);
        builder.Property(x => x.MinPrice).HasPrecision(18, 2);
        builder.Property(x => x.MaxPrice).HasPrecision(18, 2);
        builder.Property(x => x.VisitFee).HasPrecision(18, 2);
        builder.Property(x => x.InspectionFee).HasPrecision(18, 2);
        builder.Property(x => x.FeeDisclosureEn).HasMaxLength(500);
        builder.Property(x => x.FeeDisclosureNe).HasMaxLength(500);
        builder.Property(x => x.WhatsIncludedEn).HasMaxLength(1000);
        builder.Property(x => x.WhatsIncludedNe).HasMaxLength(1000);
        builder.Property(x => x.DefaultDurationMinutes).HasDefaultValue((short)120);
        builder.Property(x => x.MaxQuantity).HasDefaultValue((short)20);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.CategoryId, x.IsActive, x.SortOrder })
            .HasDatabaseName("IX_Services_CategoryId_IsActive_SortOrder");
    }
}
