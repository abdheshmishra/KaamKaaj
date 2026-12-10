using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Quotes;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Bookings;

internal sealed class ExtraWorkFlagConfiguration : IEntityTypeConfiguration<ExtraWorkFlag>
{
    public void Configure(EntityTypeBuilder<ExtraWorkFlag> builder)
    {
        builder.ToTable("ExtraWorkFlags", BookingTables.Schema,
            t => t.HasCheck("Resolved", "([ResolvedQuoteVersionId] IS NULL AND [ResolvedAt] IS NULL) "
                                        + "OR ([ResolvedQuoteVersionId] IS NOT NULL AND [ResolvedAt] IS NOT NULL)"));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PublicId).ValueGeneratedNever();
        builder.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_ExtraWorkFlags_PublicId");
        builder.Property(x => x.Note).HasMaxLength(1000);
        builder.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.FlaggedByUserId);
        builder.HasOne<QuoteVersion>().WithMany().HasForeignKey(x => x.ResolvedQuoteVersionId);
        builder.HasIndex(x => x.BookingId).HasDatabaseName("IX_ExtraWorkFlags_BookingId");
    }
}
