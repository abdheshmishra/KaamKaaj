using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Files;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Quotes;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Bookings;

internal sealed class BookingFileConfiguration : IEntityTypeConfiguration<BookingFile>
{
    public void Configure(EntityTypeBuilder<BookingFile> builder)
    {
        builder.ToTable("BookingFiles", BookingTables.Schema, t =>
        {
            t.HasEnumCheck<BookingFileKind>(nameof(BookingFile.Kind));

            // A photo belongs to a booking or to a job request, never both and never neither.
            t.HasCheck("Owner", "([BookingId] IS NULL AND [JobRequestId] IS NOT NULL) "
                                + "OR ([BookingId] IS NOT NULL AND [JobRequestId] IS NULL)");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Kind).IsEnumText();
        builder.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId);
        builder.HasOne<JobRequest>().WithMany().HasForeignKey(x => x.JobRequestId);
        builder.HasOne<StoredFile>().WithMany().HasForeignKey(x => x.FileId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UploadedByUserId);
        builder.HasIndex(x => x.FileId).IsUnique().HasDatabaseName("UX_BookingFiles_FileId");
    }
}
