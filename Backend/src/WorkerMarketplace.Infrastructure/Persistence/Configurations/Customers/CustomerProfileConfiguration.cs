using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Customers;
using WorkerMarketplace.Core.Files;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Customers;

internal sealed class CustomerProfileConfiguration : IEntityTypeConfiguration<CustomerProfile>
{
    public void Configure(EntityTypeBuilder<CustomerProfile> builder)
    {
        builder.ToTable("CustomerProfiles", CustomerTables.Schema);
        builder.HasKey(x => x.UserId);
        builder.Property(x => x.UserId).ValueGeneratedNever();
        builder.HasOne<User>().WithOne().HasForeignKey<CustomerProfile>(x => x.UserId);
        builder.HasOne<StoredFile>().WithMany().HasForeignKey(x => x.ProfilePhotoFileId);
    }
}
