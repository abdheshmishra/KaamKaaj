using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Files;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations;

// Table mappings for schemas "fil" (SCHEMA_TABLES §10) and "cat" (§4).

internal static class Cat
{
    public const string Schema = "cat";

    /// <summary>The 6 MVP categories (D-027), seeded Inactive with English names only; admins add Nepali and activate.</summary>
    public static readonly (Guid PublicId, string NameEn)[] SeedCategories =
    [
        (new Guid("01938f00-0a01-7b00-8000-000000000001"), "Plumbing"),
        (new Guid("01938f00-0a01-7b00-8000-000000000002"), "Electrical"),
        (new Guid("01938f00-0a01-7b00-8000-000000000003"), "Carpentry"),
        (new Guid("01938f00-0a01-7b00-8000-000000000004"), "Painting"),
        (new Guid("01938f00-0a01-7b00-8000-000000000005"), "Cleaning"),
        (new Guid("01938f00-0a01-7b00-8000-000000000006"), "Masonry"),
    ];

    /// <summary>System-versioned table with hidden UTC period columns (DB-07), history in <c>&lt;Table&gt;History</c>.</summary>
    public static void Temporal<T>(EntityTypeBuilder<T> b, string table, Action<TableBuilder<T>> configure) where T : class
    {
        b.ToTable(table, Schema, t =>
        {
            t.IsTemporal(h =>
            {
                h.HasPeriodStart("ValidFromUtc");
                h.HasPeriodEnd("ValidToUtc");
                h.UseHistoryTable(table + "History", Schema);
            });
            configure(t);
        });
        b.Property<DateTime>("ValidFromUtc").HasColumnType("datetime2").HasConversion((ValueConverter?)null);
        b.Property<DateTime>("ValidToUtc").HasColumnType("datetime2").HasConversion((ValueConverter?)null);
    }
}

internal sealed class StoredFileConfiguration : IEntityTypeConfiguration<StoredFile>
{
    public void Configure(EntityTypeBuilder<StoredFile> b)
    {
        b.ToTable("Files", "fil", t =>
        {
            t.HasEnumCheck<FilePurpose>(nameof(StoredFile.Purpose));
            t.HasEnumCheck<FileSensitivity>(nameof(StoredFile.Sensitivity));
            t.HasEnumCheck<FileScanStatus>(nameof(StoredFile.ScanStatus));
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.PublicId).ValueGeneratedNever();
        b.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_Files_PublicId");
        b.Property(x => x.StorageKey).HasMaxLength(400);
        b.HasIndex(x => x.StorageKey).IsUnique().HasDatabaseName("UX_Files_StorageKey");
        b.Property(x => x.OriginalFileName).HasMaxLength(255);
        b.Property(x => x.ContentType).IsCode(100);
        b.Property(x => x.Sha256).HasColumnType("varbinary(32)");
        b.Property(x => x.Purpose).IsEnumText();
        b.Property(x => x.Sensitivity).IsEnumText();
        b.Property(x => x.ScanStatus).IsEnumText();
        b.HasOne<Core.Identity.User>().WithMany().HasForeignKey(x => x.UploadedByUserId);
    }
}

internal sealed class ServiceCategoryConfiguration : IEntityTypeConfiguration<ServiceCategory>
{
    public void Configure(EntityTypeBuilder<ServiceCategory> b)
    {
        Cat.Temporal(b, "ServiceCategories", t =>
            t.HasCheck(nameof(ServiceCategory.NameNe), "[IsActive] = 0 OR [NameNe] IS NOT NULL")); // UX-38
        b.HasKey(x => x.Id);
        b.Property(x => x.PublicId).ValueGeneratedNever();
        b.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_ServiceCategories_PublicId");
        b.Property(x => x.NameEn).HasMaxLength(100);
        b.Property(x => x.NameNe).HasMaxLength(100);
        b.Property(x => x.DescriptionEn).HasMaxLength(500);
        b.Property(x => x.DescriptionNe).HasMaxLength(500);
        b.HasOne<StoredFile>().WithMany().HasForeignKey(x => x.IconFileId);
        b.Property(x => x.RowVersion).IsRowVersion();

        b.HasData(Cat.SeedCategories.Select((c, i) => new ServiceCategory
        {
            Id = i + 1, PublicId = c.PublicId, NameEn = c.NameEn, SortOrder = i + 1, IsActive = false,
            CreatedAtUtc = ModelHelpers.SeedTimeUtc,
        }));
    }
}

internal sealed class ServiceConfiguration : IEntityTypeConfiguration<Service>
{
    public void Configure(EntityTypeBuilder<Service> b)
    {
        Cat.Temporal(b, "Services", t =>
        {
            t.HasEnumCheck<BookingMode>(nameof(Service.BookingMode));
            t.HasEnumCheck<PriceBasis>(nameof(Service.PriceBasis), nullable: true);
            t.HasCheck(nameof(Service.NameNe), "[IsActive] = 0 OR [NameNe] IS NOT NULL"); // UX-38
            t.HasCheckConstraint("CK_Services_PriceRange", "[MinPrice] IS NULL OR [MaxPrice] IS NULL OR [MinPrice] <= [MaxPrice]");
            // An active fixed-price service must have a basis and a range (UX-39).
            t.HasCheckConstraint("CK_Services_ActiveNeedsRange",
                "[IsActive] = 0 OR [BookingMode] = 'Quotation' OR ([PriceBasis] IS NOT NULL AND [MinPrice] IS NOT NULL AND [MaxPrice] IS NOT NULL)");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.PublicId).ValueGeneratedNever();
        b.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_Services_PublicId");
        b.HasOne<ServiceCategory>().WithMany().HasForeignKey(x => x.CategoryId);
        b.Property(x => x.NameEn).HasMaxLength(100);
        b.Property(x => x.NameNe).HasMaxLength(100);
        b.Property(x => x.DescriptionEn).HasMaxLength(500);
        b.Property(x => x.DescriptionNe).HasMaxLength(500);
        b.Property(x => x.BookingMode).IsEnumText();
        b.Property(x => x.PriceBasis).HasConversion<string>().HasMaxLength(30).IsUnicode(false);
        b.Property(x => x.UnitNameEn).HasMaxLength(30);
        b.Property(x => x.UnitNameNe).HasMaxLength(30);
        b.Property(x => x.MinHours).HasPrecision(5, 2);
        b.Property(x => x.MinPrice).HasPrecision(18, 2);
        b.Property(x => x.MaxPrice).HasPrecision(18, 2);
        b.Property(x => x.VisitFee).HasPrecision(18, 2);
        b.Property(x => x.InspectionFee).HasPrecision(18, 2);
        b.Property(x => x.FeeDisclosureEn).HasMaxLength(500);
        b.Property(x => x.FeeDisclosureNe).HasMaxLength(500);
        b.Property(x => x.WhatsIncludedEn).HasMaxLength(1000);
        b.Property(x => x.WhatsIncludedNe).HasMaxLength(1000);
        b.Property(x => x.DefaultDurationMinutes).HasDefaultValue((short)120);
        b.Property(x => x.MaxQuantity).HasDefaultValue((short)20);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.CategoryId, x.IsActive, x.SortOrder }).HasDatabaseName("IX_Services_CategoryId_IsActive_SortOrder");
    }
}

internal sealed class CommissionRuleConfiguration : IEntityTypeConfiguration<CommissionRule>
{
    public void Configure(EntityTypeBuilder<CommissionRule> b)
    {
        b.ToTable("CommissionRules", Cat.Schema, t =>
        {
            t.HasTrigger(AppendOnlyTables.Get(Cat.Schema, "CommissionRules").TriggerName);
            t.HasCheck(nameof(CommissionRule.CommissionPercent), "[CommissionPercent] >= 0 AND [CommissionPercent] <= 100");
        });
        b.HasKey(x => x.Id);
        b.HasOne<ServiceCategory>().WithMany().HasForeignKey(x => x.CategoryId);
        b.Property(x => x.CommissionPercent).HasPrecision(5, 2);
        // One current rule per category.
        b.HasIndex(x => x.CategoryId).IsUnique().HasDatabaseName("UX_CommissionRules_CategoryId_Current")
            .HasFilter("[EffectiveToUtc] IS NULL");
    }
}
