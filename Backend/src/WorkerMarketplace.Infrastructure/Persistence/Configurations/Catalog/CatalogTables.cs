using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Catalog;

/// <summary>Shared settings for the catalog and pricing tables (schema "cat").</summary>
internal static class CatalogTables
{
    public const string Schema = "cat";

    /// <summary>
    /// The six launch categories, seeded inactive with English names only; admins add Nepali names and activate them.
    /// </summary>
    public static readonly (Guid PublicId, string NameEn)[] SeedCategories =
    [
        (new Guid("01938f00-0a01-7b00-8000-000000000001"), "Plumbing"),
        (new Guid("01938f00-0a01-7b00-8000-000000000002"), "Electrical"),
        (new Guid("01938f00-0a01-7b00-8000-000000000003"), "Carpentry"),
        (new Guid("01938f00-0a01-7b00-8000-000000000004"), "Painting"),
        (new Guid("01938f00-0a01-7b00-8000-000000000005"), "Cleaning"),
        (new Guid("01938f00-0a01-7b00-8000-000000000006"), "Masonry"),
    ];

    /// <summary>
    /// Maps a temporal table: SQL Server keeps every past version in <c>&lt;Table&gt;History</c>,
    /// using hidden UTC period columns.
    /// </summary>
    public static void Temporal<T>(EntityTypeBuilder<T> builder, string table, Action<TableBuilder<T>> configure)
        where T : class
    {
        builder.ToTable(table, Schema, t =>
        {
            t.IsTemporal(h =>
            {
                h.HasPeriodStart("ValidFromUtc");
                h.HasPeriodEnd("ValidToUtc");
                h.UseHistoryTable(table + "History", Schema);
            });
            configure(t);
        });

        // SQL Server requires plain datetime2 for the period columns (the datetime2(3) convention doesn't apply).
        builder.Property<DateTime>("ValidFromUtc").HasColumnType("datetime2").HasConversion((ValueConverter?)null);
        builder.Property<DateTime>("ValidToUtc").HasColumnType("datetime2").HasConversion((ValueConverter?)null);
    }
}
