using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Payments;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Trust;

internal sealed class DisputeResolutionConfiguration : IEntityTypeConfiguration<DisputeResolution>
{
    public void Configure(EntityTypeBuilder<DisputeResolution> builder)
    {
        builder.ToTable("DisputeResolutions", TrustTables.Schema,
            t => t.HasEnumCheck<DisputeFinalStatus>(nameof(DisputeResolution.FinalBookingStatus)));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ReasonNote).HasMaxLength(2000);
        builder.Property(x => x.FinalBookingStatus).IsEnumText();
        builder.HasOne<SupportCase>().WithMany().HasForeignKey(x => x.CaseId);
        builder.HasIndex(x => x.CaseId).IsUnique().HasDatabaseName("UX_DisputeResolutions_CaseId");
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.ResolvedByUserId);
        builder.HasOne<Booking>().WithMany().HasForeignKey(x => x.FollowUpBookingId);
    }
}

internal sealed class DisputeOutcomeConfiguration : IEntityTypeConfiguration<DisputeOutcome>
{
    public void Configure(EntityTypeBuilder<DisputeOutcome> builder)
    {
        builder.ToTable("DisputeOutcomes", TrustTables.Schema, t =>
        {
            t.HasEnumCheck<DisputeOutcomeType>(nameof(DisputeOutcome.Outcome));
            t.HasEnumCheck<FaultParty>(nameof(DisputeOutcome.FaultParty), nullable: true);
            t.HasCheck(nameof(DisputeOutcome.Amount), "[Amount] IS NULL OR [Amount] > 0");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Outcome).IsEnumText();
        builder.Property(x => x.FaultParty).IsEnumText();
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.HasOne<DisputeResolution>().WithMany().HasForeignKey(x => x.ResolutionId);
        builder.HasOne<Refund>().WithMany().HasForeignKey(x => x.RefundId);
        builder.HasIndex(x => new { x.ResolutionId, x.Outcome }).IsUnique()
            .HasDatabaseName("UX_DisputeOutcomes_ResolutionId_Outcome");
    }
}
