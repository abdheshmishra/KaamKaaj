using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Catalog;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Catalog;

internal sealed class CommissionRuleConfiguration : IEntityTypeConfiguration<CommissionRule>
{
    public void Configure(EntityTypeBuilder<CommissionRule> builder)
    {
        builder.ToTable("CommissionRules", CatalogTables.Schema, t =>
        {
            t.HasTrigger(AppendOnlyTables.Get(CatalogTables.Schema, "CommissionRules").TriggerName);
            t.HasCheck(
                nameof(CommissionRule.CommissionPercent),
                "[CommissionPercent] >= 0 AND [CommissionPercent] <= 100");
        });
        builder.HasKey(x => x.Id);
        builder.HasOne<ServiceCategory>().WithMany().HasForeignKey(x => x.CategoryId);
        builder.Property(x => x.CommissionPercent).HasPrecision(5, 2);

        // One current rule per category.
        builder.HasIndex(x => x.CategoryId)
            .IsUnique()
            .HasDatabaseName("UX_CommissionRules_CategoryId_Current")
            .HasFilter("[EffectiveTo] IS NULL");
    }
}
