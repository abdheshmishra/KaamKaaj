using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Files;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Trust;

internal sealed class CaseMessageConfiguration : IEntityTypeConfiguration<CaseMessage>
{
    public void Configure(EntityTypeBuilder<CaseMessage> builder)
    {
        builder.ToTable("CaseMessages", TrustTables.Schema, t =>
        {
            t.HasTrigger(AppendOnlyTables.Get(TrustTables.Schema, "CaseMessages").TriggerName);
            t.HasEnumCheck<CaseMessageVisibility>(nameof(CaseMessage.Visibility));

            // A message is some text, a photo, or both.
            t.HasCheck("Content", "[Body] IS NOT NULL OR [FileId] IS NOT NULL");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PublicId).ValueGeneratedNever();
        builder.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_CaseMessages_PublicId");
        builder.Property(x => x.Visibility).IsEnumText();
        builder.Property(x => x.Body).HasMaxLength(2000);
        builder.HasOne<SupportCase>().WithMany().HasForeignKey(x => x.CaseId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.AuthorUserId);
        builder.HasOne<StoredFile>().WithMany().HasForeignKey(x => x.FileId);
        builder.HasIndex(x => new { x.CaseId, x.CreatedAt }).HasDatabaseName("IX_CaseMessages_CaseId_CreatedAt");
    }
}
