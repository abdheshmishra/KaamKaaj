using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Trust;

internal sealed class ReviewReplyConfiguration : IEntityTypeConfiguration<ReviewReply>
{
    public void Configure(EntityTypeBuilder<ReviewReply> builder)
    {
        builder.ToTable("ReviewReplies", TrustTables.Schema,
            t => t.HasTrigger(AppendOnlyTables.Get(TrustTables.Schema, "ReviewReplies").TriggerName));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Body).HasMaxLength(1000);

        // One reply per review.
        builder.HasOne<Review>().WithOne().HasForeignKey<ReviewReply>(x => x.ReviewId);
        builder.HasIndex(x => x.ReviewId).IsUnique().HasDatabaseName("UX_ReviewReplies_ReviewId");
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.AuthorUserId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.HiddenByUserId);
        builder.HasOne<ReasonCode>().WithMany().HasForeignKey(x => x.HiddenReasonCodeId);
    }
}
