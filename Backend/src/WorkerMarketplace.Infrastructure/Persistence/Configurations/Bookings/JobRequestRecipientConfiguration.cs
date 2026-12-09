using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Quotes;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Bookings;

internal sealed class JobRequestRecipientConfiguration : IEntityTypeConfiguration<JobRequestRecipient>
{
    public void Configure(EntityTypeBuilder<JobRequestRecipient> builder)
    {
        builder.ToTable("JobRequestRecipients", BookingTables.Schema,
            t => t.HasEnumCheck<RecipientResponse>(nameof(JobRequestRecipient.Response)));
        builder.HasKey(x => new { x.JobRequestId, x.ProviderId });
        builder.Property(x => x.Response).IsEnumText();
        builder.HasOne<JobRequest>().WithMany().HasForeignKey(x => x.JobRequestId);
        builder.HasOne<Provider>().WithMany().HasForeignKey(x => x.ProviderId);
        builder.HasOne<ReasonCode>().WithMany().HasForeignKey(x => x.DeclineReasonCodeId);

        // The provider's inbox.
        builder.HasIndex(x => new { x.ProviderId, x.Response })
            .HasDatabaseName("IX_JobRequestRecipients_ProviderId_Response");
    }
}
