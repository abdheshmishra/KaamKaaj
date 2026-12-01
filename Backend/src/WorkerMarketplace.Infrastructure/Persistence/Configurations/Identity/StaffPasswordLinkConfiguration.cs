using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Identity;

internal sealed class StaffPasswordLinkConfiguration : IEntityTypeConfiguration<StaffPasswordLink>
{
    public void Configure(EntityTypeBuilder<StaffPasswordLink> builder)
    {
        builder.ToTable("StaffPasswordLinks", IdentityTables.Schema, t =>
            t.HasEnumCheck<StaffPasswordLinkPurpose>(nameof(StaffPasswordLink.Purpose)));
        builder.HasKey(x => x.Id);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.IssuedByUserId);
        builder.Property(x => x.Purpose).IsEnumText();
        builder.Property(x => x.TokenHash).HasColumnType("varbinary(32)");
        builder.HasIndex(x => x.TokenHash).IsUnique().HasDatabaseName("UX_StaffPasswordLinks_TokenHash");
    }
}
