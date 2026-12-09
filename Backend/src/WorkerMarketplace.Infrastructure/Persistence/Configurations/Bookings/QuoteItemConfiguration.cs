using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Quotes;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Bookings;

internal sealed class QuoteItemConfiguration : IEntityTypeConfiguration<QuoteItem>
{
    public void Configure(EntityTypeBuilder<QuoteItem> builder)
    {
        builder.ToTable("QuoteItems", BookingTables.Schema, t =>
        {
            t.HasEnumCheck<QuoteItemType>(nameof(QuoteItem.ItemType));
            t.HasCheck("Quantity", "[Quantity] > 0");
            t.HasCheck("UnitPrice", "[UnitPrice] >= 0");
            t.HasTrigger(AppendOnlyTables.Get(BookingTables.Schema, "QuoteItems").TriggerName);
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ItemType).IsEnumText();
        builder.Property(x => x.Description).HasMaxLength(300);
        builder.Property(x => x.Unit).HasMaxLength(30);
        builder.Property(x => x.Quantity).HasPrecision(10, 2);
        builder.Property(x => x.UnitPrice).HasPrecision(18, 2);
        builder.Property(x => x.Amount).HasPrecision(18, 2)
            .HasComputedColumnSql("CAST(ROUND([Quantity] * [UnitPrice], 2) AS decimal(18,2))", stored: true);
        builder.HasOne<QuoteVersion>().WithMany().HasForeignKey(x => x.QuoteVersionId);
        builder.HasIndex(x => new { x.QuoteVersionId, x.LineNo }).IsUnique()
            .HasDatabaseName("UX_QuoteItems_QuoteVersionId_LineNo");
    }
}
