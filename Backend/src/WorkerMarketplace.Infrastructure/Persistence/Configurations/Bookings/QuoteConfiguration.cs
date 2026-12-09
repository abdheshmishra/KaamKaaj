using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Quotes;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Bookings;

internal sealed class QuoteConfiguration : IEntityTypeConfiguration<Quote>
{
    public void Configure(EntityTypeBuilder<Quote> builder)
    {
        builder.ToTable("Quotes", BookingTables.Schema, t =>
        {
            t.HasEnumCheck<QuotePurpose>(nameof(Quote.Purpose));
            t.HasCheck("Owner", "[JobRequestId] IS NOT NULL OR [BookingId] IS NOT NULL");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PublicId).ValueGeneratedNever();
        builder.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_Quotes_PublicId");
        builder.Property(x => x.Purpose).IsEnumText();
        builder.HasOne<JobRequest>().WithMany().HasForeignKey(x => x.JobRequestId);
        builder.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId);
        builder.HasOne<Provider>().WithMany().HasForeignKey(x => x.ProviderId);

        // One first quote per provider and request.
        builder.HasIndex(x => new { x.JobRequestId, x.ProviderId }).IsUnique()
            .HasDatabaseName("UX_Quotes_JobRequestId_ProviderId")
            .HasFilter("[JobRequestId] IS NOT NULL AND [BookingId] IS NULL");
    }
}
