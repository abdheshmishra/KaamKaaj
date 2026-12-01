using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Providers;

internal sealed class AvailabilityRuleConfiguration : IEntityTypeConfiguration<AvailabilityRule>
{
    public void Configure(EntityTypeBuilder<AvailabilityRule> builder)
    {
        builder.ToTable("AvailabilityRules", ProviderTables.Schema, t =>
        {
            t.HasCheck(nameof(AvailabilityRule.DayOfWeek), "[DayOfWeek] BETWEEN 0 AND 6");
            t.HasCheckConstraint("CK_AvailabilityRules_StartBeforeEnd", "[StartTime] < [EndTime]");
        });
        builder.HasKey(x => x.Id);
        builder.HasOne<Provider>().WithMany().HasForeignKey(x => x.ProviderId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.MemberUserId);
        builder.Property(x => x.StartTime).HasColumnType("time(0)");
        builder.Property(x => x.EndTime).HasColumnType("time(0)");
        builder.Property(x => x.IsActive).HasDefaultValue(true);
        builder.HasIndex(x => new { x.ProviderId, x.DayOfWeek })
            .HasDatabaseName("IX_AvailabilityRules_ProviderId_DayOfWeek");
    }
}
