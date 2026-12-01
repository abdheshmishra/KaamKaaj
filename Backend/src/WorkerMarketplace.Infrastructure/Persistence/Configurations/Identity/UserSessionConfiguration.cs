using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Identity;

internal sealed class UserSessionConfiguration : IEntityTypeConfiguration<UserSession>
{
    public void Configure(EntityTypeBuilder<UserSession> builder)
    {
        builder.ToTable("UserSessions", IdentityTables.Schema, t => t.HasEnumCheck<ClientApp>(nameof(UserSession.App)));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PublicId).ValueGeneratedNever();
        builder.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_UserSessions_PublicId");
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        builder.Property(x => x.ActiveRoleId).HasConversion<short>();
        builder.HasOne<Role>().WithMany().HasForeignKey(x => x.ActiveRoleId);
        builder.Property(x => x.App).IsEnumText();
        builder.Property(x => x.DeviceName).HasMaxLength(100);
        builder.Property(x => x.Platform).IsCode(20);
        builder.Property(x => x.RevokedReason).IsCode(30);
        builder.HasIndex(x => new { x.UserId, x.RevokedAt }).HasDatabaseName("IX_UserSessions_UserId_RevokedAt");
    }
}
