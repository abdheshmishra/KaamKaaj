using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Identity;

internal sealed class StaffPermissionConfiguration : IEntityTypeConfiguration<StaffPermission>
{
    public void Configure(EntityTypeBuilder<StaffPermission> builder)
    {
        IdentityTables.AppendOnly(builder, "StaffPermissions",
            t => t.HasCheck(nameof(StaffPermission.GrantedByUserId), "[GrantedByUserId] <> [UserId]"));
        builder.HasKey(x => x.Id);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        builder.HasOne<Permission>().WithMany().HasForeignKey(x => x.PermissionId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.GrantedByUserId);
        builder.HasIndex(x => new { x.UserId, x.PermissionId }).IsUnique()
            .HasDatabaseName("UX_StaffPermissions_UserId_PermissionId_Active")
            .HasFilter("[RevokedAt] IS NULL");
    }
}
