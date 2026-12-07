using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Customers;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Customers;

internal sealed class AddressConfiguration : IEntityTypeConfiguration<Address>
{
    public void Configure(EntityTypeBuilder<Address> builder)
    {
        builder.ToTable("Addresses", CustomerTables.Schema, t =>
            t.HasCheck("Pin", "([Latitude] IS NULL AND [Longitude] IS NULL) "
                              + "OR ([Latitude] IS NOT NULL AND [Longitude] IS NOT NULL)"));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PublicId).ValueGeneratedNever();
        builder.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_Addresses_PublicId");
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        builder.HasOne<Ward>().WithMany().HasForeignKey(x => x.WardId);
        builder.Property(x => x.Label).HasMaxLength(50);
        builder.Property(x => x.StreetLandmark).HasMaxLength(300);
        builder.Property(x => x.Latitude).HasPrecision(9, 6);
        builder.Property(x => x.Longitude).HasPrecision(9, 6);
        builder.Property(x => x.RowVersion).IsRowVersion();

        // At most one default address per customer, among the ones not deleted.
        builder.HasIndex(x => x.UserId)
            .IsUnique()
            .HasDatabaseName("UX_Addresses_UserId_Default")
            .HasFilter("[IsDefault] = 1 AND [IsDeleted] = 0");
        builder.HasIndex(x => new { x.UserId, x.IsDeleted }).HasDatabaseName("IX_Addresses_UserId_IsDeleted");
    }
}
