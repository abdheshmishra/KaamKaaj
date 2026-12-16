using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Trust;

internal sealed class ReviewConfiguration : IEntityTypeConfiguration<Review>
{
    public void Configure(EntityTypeBuilder<Review> builder)
    {
        builder.ToTable("Reviews", TrustTables.Schema, t =>
        {
            t.HasTrigger(AppendOnlyTables.Get(TrustTables.Schema, "Reviews").TriggerName);
            t.HasCheck("Rating", "[Rating] BETWEEN 1 AND 5");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PublicId).ValueGeneratedNever();
        builder.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_Reviews_PublicId");
        builder.Property(x => x.Comment).HasMaxLength(1000);
        builder.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.ReviewerUserId);
        builder.HasOne<Provider>().WithMany().HasForeignKey(x => x.ProviderId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.MemberUserId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.HiddenByUserId);
        builder.HasOne<ReasonCode>().WithMany().HasForeignKey(x => x.HiddenReasonCodeId);

        // One review per booking and reviewer (FR-REV-002).
        builder.HasIndex(x => new { x.BookingId, x.ReviewerUserId }).IsUnique()
            .HasDatabaseName("UX_Reviews_BookingId_ReviewerUserId");
        builder.HasIndex(x => new { x.ProviderId, x.HiddenAt, x.CreatedAt })
            .IsDescending(false, false, true).HasDatabaseName("IX_Reviews_ProviderId_HiddenAt_CreatedAt");
        builder.HasIndex(x => new { x.ReviewerUserId, x.CreatedAt }).HasDatabaseName("IX_Reviews_ReviewerUserId_CreatedAt");
    }
}
