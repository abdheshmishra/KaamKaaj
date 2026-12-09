using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Operations;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Bookings;

internal sealed class BookingStatusChangeConfiguration : IEntityTypeConfiguration<BookingStatusChange>
{
    public void Configure(EntityTypeBuilder<BookingStatusChange> builder)
    {
        builder.ToTable("BookingStatusHistory", BookingTables.Schema, t =>
        {
            t.HasTrigger(AppendOnlyTables.Get(BookingTables.Schema, "BookingStatusHistory").TriggerName);
            t.HasEnumCheck<BookingStatus>(nameof(BookingStatusChange.FromStatus), nullable: true);
            t.HasEnumCheck<BookingStatus>(nameof(BookingStatusChange.ToStatus));
            t.HasCheck(nameof(BookingStatusChange.ActorRole),
                ModelHelpers.InList(nameof(BookingStatusChange.ActorRole), ActorRoles.All));
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.FromStatus).IsEnumText();
        builder.Property(x => x.ToStatus).IsEnumText();
        builder.Property(x => x.Action).IsCode(50);
        builder.Property(x => x.ActorRole).IsCode(30);
        builder.Property(x => x.Note).HasMaxLength(500);
        builder.Property(x => x.CorrelationId).IsCode(64);
        builder.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.ActorUserId);
        builder.HasOne<ReasonCode>().WithMany().HasForeignKey(x => x.ReasonCodeId);
        builder.HasIndex(x => new { x.BookingId, x.OccurredAt })
            .HasDatabaseName("IX_BookingStatusHistory_BookingId_OccurredAt");
    }
}
