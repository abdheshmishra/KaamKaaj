using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Files;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Providers;

internal sealed class KycDocumentConfiguration : IEntityTypeConfiguration<KycDocument>
{
    public void Configure(EntityTypeBuilder<KycDocument> builder)
    {
        builder.ToTable("KycDocuments", ProviderTables.Schema, t =>
        {
            t.HasEnumCheck<KycDocumentType>(nameof(KycDocument.DocumentType));
            t.HasEnumCheck<KycReviewStatus>(nameof(KycDocument.ReviewStatus));
        });
        builder.HasKey(x => x.Id);
        builder.HasOne<ProviderApplication>().WithMany().HasForeignKey(x => x.ApplicationId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.OwnerUserId);
        builder.HasOne<StoredFile>().WithMany().HasForeignKey(x => x.FileId);
        builder.HasOne<District>().WithMany().HasForeignKey(x => x.IssueDistrictId);
        builder.Property(x => x.DocumentType).IsEnumText();
        builder.Property(x => x.ReviewStatus).IsEnumText();
        builder.Property(x => x.DocumentNumber).HasMaxLength(50);
        builder.Property(x => x.IsActive).HasDefaultValue(true);
    }
}
