using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Providers;

internal sealed class DayOffConfiguration : IEntityTypeConfiguration<DayOff>
{
    public void Configure(EntityTypeBuilder<DayOff> builder)
    {
        builder.ToTable("DaysOff", ProviderTables.Schema);
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PublicId).ValueGeneratedNever();
        builder.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_DaysOff_PublicId");
        builder.HasOne<Provider>().WithMany().HasForeignKey(x => x.ProviderId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.MemberUserId);
        builder.Property(x => x.Note).HasMaxLength(200);
        builder.Property(x => x.IsActive).HasDefaultValue(true);

        // One row per person (or company) and date; removed rows are hidden and re-used when the date is added again.
        // No filter: rows without a member (individuals, company closed days) must be unique too.
        builder.HasIndex(x => new { x.ProviderId, x.MemberUserId, x.OffDate })
            .IsUnique()
            .HasDatabaseName("UX_DaysOff_ProviderId_MemberUserId_OffDate")
            .HasFilter(null);
    }
}
