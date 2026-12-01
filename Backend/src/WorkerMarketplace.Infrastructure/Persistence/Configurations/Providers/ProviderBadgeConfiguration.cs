using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Providers;

internal sealed class ProviderBadgeConfiguration : IEntityTypeConfiguration<ProviderBadge>
{
    public void Configure(EntityTypeBuilder<ProviderBadge> builder)
    {
        builder.ToTable("ProviderBadges", ProviderTables.Schema, t =>
        {
            t.HasEnumCheck<BadgeType>(nameof(ProviderBadge.Badge));
            t.HasCheck(nameof(ProviderBadge.CategoryId), "[Badge] <> 'SkillChecked' OR [CategoryId] IS NOT NULL");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PublicId).ValueGeneratedNever();
        builder.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_ProviderBadges_PublicId");
        builder.HasOne<Provider>().WithMany().HasForeignKey(x => x.ProviderId);
        builder.HasOne<ServiceCategory>().WithMany().HasForeignKey(x => x.CategoryId);
        builder.Property(x => x.Badge).IsEnumText();
        builder.Property(x => x.EvidenceNote).HasMaxLength(500);
        builder.HasIndex(x => new { x.ProviderId, x.Badge, x.CategoryId }, "UX_ProviderBadges_Current").IsUnique()
            .HasFilter("[RevokedAt] IS NULL");
    }
}
