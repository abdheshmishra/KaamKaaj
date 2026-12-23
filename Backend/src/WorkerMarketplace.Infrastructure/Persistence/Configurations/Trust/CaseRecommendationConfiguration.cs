using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Trust;

internal sealed class CaseRecommendationConfiguration : IEntityTypeConfiguration<CaseRecommendation>
{
    public void Configure(EntityTypeBuilder<CaseRecommendation> builder)
    {
        builder.ToTable("CaseRecommendations", TrustTables.Schema, t =>
        {
            t.HasTrigger(AppendOnlyTables.Get(TrustTables.Schema, "CaseRecommendations").TriggerName);
            t.HasCheck(nameof(CaseRecommendation.RecommendedOutcomesJson), "ISJSON([RecommendedOutcomesJson]) = 1");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.RecommendedOutcomesJson).HasMaxLength(1000);
        builder.Property(x => x.Note).HasMaxLength(1000);
        builder.HasOne<SupportCase>().WithMany().HasForeignKey(x => x.CaseId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.AgentUserId);
        builder.HasIndex(x => x.CaseId).HasDatabaseName("IX_CaseRecommendations_CaseId");
    }
}
