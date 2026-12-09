using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Bookings;

internal sealed class BookingOtpConfiguration : IEntityTypeConfiguration<BookingOtp>
{
    public void Configure(EntityTypeBuilder<BookingOtp> builder)
    {
        builder.ToTable("BookingOtps", BookingTables.Schema, t =>
        {
            t.HasEnumCheck<BookingCodePurpose>(nameof(BookingOtp.Purpose));
            t.HasCheck("Attempts", "[AttemptCount] <= [MaxAttempts]");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Purpose).IsEnumText();
        builder.Property(x => x.CodeEncrypted).HasMaxLength(128);
        builder.Property(x => x.CodeHash).HasMaxLength(32);
        builder.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.ConsumedByUserId);

        // One live code per booking and purpose.
        builder.HasIndex(x => new { x.BookingId, x.Purpose }).IsUnique()
            .HasDatabaseName("UX_BookingOtps_BookingId_Purpose_Live")
            .HasFilter("[ConsumedAt] IS NULL AND [InvalidatedAt] IS NULL");
    }
}
