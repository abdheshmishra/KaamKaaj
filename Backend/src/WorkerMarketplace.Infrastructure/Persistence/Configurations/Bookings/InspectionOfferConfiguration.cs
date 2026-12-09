using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Quotes;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Bookings;

internal sealed class InspectionOfferConfiguration : IEntityTypeConfiguration<InspectionOffer>
{
    public void Configure(EntityTypeBuilder<InspectionOffer> builder)
    {
        builder.ToTable("InspectionOffers", BookingTables.Schema, t =>
        {
            t.HasEnumCheck<InspectionOfferStatus>(nameof(InspectionOffer.Status));
            t.HasCheck("Slot", "[ProposedSlotStart] < [ProposedSlotEnd]");
            t.HasCheck("Fee", "[Fee] >= 0");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PublicId).ValueGeneratedNever();
        builder.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_InspectionOffers_PublicId");
        builder.Property(x => x.Fee).HasPrecision(18, 2);
        builder.Property(x => x.TermsText).HasMaxLength(1000);
        builder.Property(x => x.Status).IsEnumText();
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasOne<JobRequest>().WithMany().HasForeignKey(x => x.JobRequestId);
        builder.HasOne<Provider>().WithMany().HasForeignKey(x => x.ProviderId);

        // One open offer per provider and request.
        builder.HasIndex(x => new { x.JobRequestId, x.ProviderId }).IsUnique()
            .HasDatabaseName("UX_InspectionOffers_JobRequestId_ProviderId_Offered")
            .HasFilter("[Status] = 'Offered'");
    }
}
