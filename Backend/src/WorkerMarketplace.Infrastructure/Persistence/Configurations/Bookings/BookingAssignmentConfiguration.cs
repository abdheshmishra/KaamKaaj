using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Bookings;

internal sealed class BookingAssignmentConfiguration : IEntityTypeConfiguration<BookingAssignment>
{
    public void Configure(EntityTypeBuilder<BookingAssignment> builder)
    {
        builder.ToTable("BookingAssignments", BookingTables.Schema, t =>
        {
            t.HasEnumCheck<ProviderType>(nameof(BookingAssignment.ProviderType));
            t.HasEnumCheck<AssignmentEndReason>(nameof(BookingAssignment.EndReason), nullable: true);
            t.HasCheck("Slot", "[SlotStart] < [SlotEnd]");

            // Individuals do their own jobs; company jobs always name the member.
            t.HasCheck("Member", "([ProviderType] = 'Individual' AND [MemberUserId] IS NULL) "
                                 + "OR ([ProviderType] = 'Company' AND [MemberUserId] IS NOT NULL)");

            // A current row has no end; an ended row says when and why.
            t.HasCheck("Ended", "([IsActive] = 1 AND [EndedAt] IS NULL AND [EndReason] IS NULL) "
                                + "OR ([IsActive] = 0 AND [EndedAt] IS NOT NULL AND [EndReason] IS NOT NULL)");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ProviderType).IsEnumText();
        builder.Property(x => x.EndReason).IsEnumText();
        builder.Property(x => x.IsActive).HasDefaultValue(true);
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId);
        builder.HasOne<Provider>().WithMany().HasForeignKey(x => x.ProviderId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.MemberUserId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.AssignedByUserId);

        // The double-booking guards. Overlapping times that start at different moments are checked by the
        // application under the provider lock.
        builder.HasIndex(x => x.BookingId).IsUnique()
            .HasDatabaseName("UX_BookingAssignments_BookingId_Active")
            .HasFilter("[IsActive] = 1");
        builder.HasIndex(x => new { x.ProviderId, x.SlotStart }).IsUnique()
            .HasDatabaseName("UX_BookingAssignments_Individual_SlotStart")
            .HasFilter("[IsActive] = 1 AND [ProviderType] = 'Individual'");
        builder.HasIndex(x => new { x.MemberUserId, x.SlotStart }).IsUnique()
            .HasDatabaseName("UX_BookingAssignments_Member_SlotStart")
            .HasFilter("[IsActive] = 1 AND [MemberUserId] IS NOT NULL");
    }
}
