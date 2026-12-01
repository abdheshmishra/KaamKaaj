using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Providers;

internal sealed class WorkerProfileConfiguration : IEntityTypeConfiguration<WorkerProfile>
{
    public void Configure(EntityTypeBuilder<WorkerProfile> builder)
    {
        builder.ToTable("WorkerProfiles", ProviderTables.Schema);
        builder.HasKey(x => x.UserId);
        builder.Property(x => x.UserId).ValueGeneratedNever();
        builder.HasOne<User>().WithOne().HasForeignKey<WorkerProfile>(x => x.UserId);
        builder.Property(x => x.LegalFullName).HasMaxLength(150);
        builder.Property(x => x.Gender).IsCode(20);
        builder.Property(x => x.AddressText).HasMaxLength(300);
        builder.HasOne<Ward>().WithMany().HasForeignKey(x => x.HomeWardId);
        builder.Property(x => x.EmergencyContactName).HasMaxLength(150);
        builder.Property(x => x.EmergencyContactPhone).IsCode(15);
        builder.Property(x => x.EmergencyContactRelation).HasMaxLength(50);
        builder.Property(x => x.RowVersion).IsRowVersion();
    }
}
