using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Customers;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Quotes;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Bookings;

internal sealed class BookingConfiguration : IEntityTypeConfiguration<Booking>
{
    public void Configure(EntityTypeBuilder<Booking> builder)
    {
        builder.ToTable("Bookings", BookingTables.Schema, t =>
        {
            t.HasEnumCheck<BookingStatus>(nameof(Booking.Status));
            t.HasEnumCheck<BookingType>(nameof(Booking.BookingType));
            t.HasEnumCheck<PaymentMethod>(nameof(Booking.PaymentMethod));
            t.HasEnumCheck<CompletionMethod>(nameof(Booking.CompletionMethod), nullable: true);
            t.HasCheck(nameof(Booking.CancelledByRole),
                "[CancelledByRole] IS NULL OR " + ModelHelpers.InList(nameof(Booking.CancelledByRole), ActorRoles.All));
            t.HasCheck("Slot", "[SlotStart] < [SlotEnd]");
            t.HasCheck("Pin", "([Latitude] IS NULL AND [Longitude] IS NULL) "
                              + "OR ([Latitude] IS NOT NULL AND [Longitude] IS NOT NULL)");

            // Every cancellation records when, by whom and why.
            t.HasCheck("Cancelled", "[Status] <> 'Cancelled' OR ([CancelledAt] IS NOT NULL "
                                    + "AND [CancelledByRole] IS NOT NULL AND [CancelReasonCodeId] IS NOT NULL)");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PublicId).ValueGeneratedNever();
        builder.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_Bookings_PublicId");
        builder.Property(x => x.BookingNumber).IsCode(20);
        builder.HasIndex(x => x.BookingNumber).IsUnique().HasDatabaseName("UX_Bookings_BookingNumber");

        builder.Property(x => x.Status).IsEnumText();
        builder.Property(x => x.BookingType).IsEnumText();
        builder.Property(x => x.PaymentMethod).IsEnumText();
        builder.Property(x => x.CompletionMethod).IsEnumText();
        builder.Property(x => x.CancelledByRole).IsCode(30);
        builder.Property(x => x.CancelPolicyCode).IsCode(50);

        builder.Property(x => x.AddressText).HasMaxLength(400);
        builder.Property(x => x.Latitude).HasPrecision(9, 6);
        builder.Property(x => x.Longitude).HasPrecision(9, 6);
        builder.Property(x => x.Description).HasMaxLength(2000);
        builder.Property(x => x.CancelNote).HasMaxLength(500);
        builder.Property(x => x.Quantity).HasPrecision(10, 2);
        builder.Property(x => x.UnitPrice).HasPrecision(18, 2);
        builder.Property(x => x.EstimatedTotal).HasPrecision(18, 2);
        builder.Property(x => x.VisitFee).HasPrecision(18, 2);
        builder.Property(x => x.InspectionFee).HasPrecision(18, 2);
        builder.Property(x => x.FinalAmount).HasPrecision(18, 2);
        builder.Property(x => x.CancellationFee).HasPrecision(18, 2);
        builder.Property(x => x.CommissionPercent).HasPrecision(5, 2);

        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasOne<User>().WithMany().HasForeignKey(x => x.CustomerUserId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.CancelledByUserId);
        builder.HasOne<Provider>().WithMany().HasForeignKey(x => x.ProviderId);
        builder.HasOne<Service>().WithMany().HasForeignKey(x => x.ServiceId);
        builder.HasOne<Address>().WithMany().HasForeignKey(x => x.AddressId);
        builder.HasOne<Ward>().WithMany().HasForeignKey(x => x.WardId);
        builder.HasOne<ReasonCode>().WithMany().HasForeignKey(x => x.CancelReasonCodeId);
        builder.HasOne<Booking>().WithMany().HasForeignKey(x => x.ParentBookingId);
        builder.HasOne<JobRequest>().WithMany().HasForeignKey(x => x.JobRequestId);
        builder.HasOne<InspectionOffer>().WithMany().HasForeignKey(x => x.InspectionOfferId);
        builder.HasOne<QuoteVersion>().WithMany().HasForeignKey(x => x.ApprovedQuoteVersionId);

        builder.HasIndex(x => new { x.CustomerUserId, x.CreatedAt })
            .IsDescending(false, true)
            .HasDatabaseName("IX_Bookings_CustomerUserId_CreatedAt");
        builder.HasIndex(x => new { x.ProviderId, x.Status, x.SlotStart })
            .HasDatabaseName("IX_Bookings_ProviderId_Status_SlotStart");

        // Search and free times read every booking in a date window for all providers of a ward at once (D-127).
        builder.HasIndex(x => x.SlotStart)
            .IncludeProperties(x => new { x.ProviderId, x.SlotEnd, x.Status })
            .HasDatabaseName("IX_Bookings_SlotStart");

        // For the timer: bookings waiting for a new price after the customer turned one down.
        builder.HasIndex(x => x.NewPriceDueAt)
            .HasDatabaseName("IX_Bookings_NewPriceDueAt")
            .HasFilter("[NewPriceDueAt] IS NOT NULL");

        // For the timers: requests waiting for an answer, and submitted work waiting for the customer.
        builder.HasIndex(x => new { x.Status, x.ResponseDueAt })
            .HasDatabaseName("IX_Bookings_Status_ResponseDueAt")
            .HasFilter("[Status] = 'Requested'");
        builder.HasIndex(x => new { x.Status, x.WorkSubmittedAt })
            .HasDatabaseName("IX_Bookings_Status_WorkSubmittedAt")
            .HasFilter("[Status] = 'WorkSubmitted'");
    }
}
