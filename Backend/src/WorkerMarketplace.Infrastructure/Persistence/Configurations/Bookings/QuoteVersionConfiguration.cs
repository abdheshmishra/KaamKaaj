using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Quotes;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Bookings;

internal sealed class QuoteVersionConfiguration : IEntityTypeConfiguration<QuoteVersion>
{
    public void Configure(EntityTypeBuilder<QuoteVersion> builder)
    {
        builder.ToTable("QuoteVersions", BookingTables.Schema, t =>
        {
            t.HasEnumCheck<QuoteVersionStatus>(nameof(QuoteVersion.Status));
            t.HasEnumCheck<DecisionChannel>(nameof(QuoteVersion.DecisionChannel), nullable: true);
            t.HasCheck("Totals", "[Total] = [Subtotal] - [Discount] AND [Discount] >= 0 AND [Total] >= 0");
            t.HasCheck("Slot", "[ProposedSlotStart] IS NULL OR [ProposedSlotEnd] IS NULL "
                               + "OR [ProposedSlotStart] < [ProposedSlotEnd]");
            t.HasTrigger(AppendOnlyTables.Get(BookingTables.Schema, "QuoteVersions").TriggerName);
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Status).IsEnumText();
        builder.Property(x => x.DecisionChannel).IsEnumText();
        builder.Property(x => x.Subtotal).HasPrecision(18, 2);
        builder.Property(x => x.Discount).HasPrecision(18, 2);
        builder.Property(x => x.Total).HasPrecision(18, 2);
        builder.Property(x => x.EstimatedDuration).HasMaxLength(50);
        builder.Property(x => x.TermsText).HasMaxLength(1000);
        builder.HasOne<Quote>().WithMany().HasForeignKey(x => x.QuoteId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.SubmittedByUserId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.DecidedByUserId);
        builder.HasIndex(x => new { x.QuoteId, x.VersionNo }).IsUnique()
            .HasDatabaseName("UX_QuoteVersions_QuoteId_VersionNo");

        // For the timer: sent prices past their validity.
        builder.HasIndex(x => new { x.Status, x.ValidUntil }).HasDatabaseName("IX_QuoteVersions_Status_ValidUntil");
    }
}
