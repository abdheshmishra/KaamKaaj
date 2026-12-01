using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Identity;

internal sealed class DeviceTokenConfiguration : IEntityTypeConfiguration<DeviceToken>
{
    public void Configure(EntityTypeBuilder<DeviceToken> builder)
    {
        builder.ToTable("DeviceTokens", IdentityTables.Schema, t =>
        {
            t.HasEnumCheck<ClientApp>(nameof(DeviceToken.App));
            t.HasCheck(
                nameof(DeviceToken.Platform),
                ModelHelpers.InList(nameof(DeviceToken.Platform), IdentityCodes.DevicePlatforms));
        });
        builder.HasKey(x => x.Id);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        builder.HasOne<UserSession>().WithMany().HasForeignKey(x => x.SessionId);
        builder.Property(x => x.App).IsEnumText();
        builder.Property(x => x.Platform).IsCode(20);
        builder.Property(x => x.Token).IsCode(512);
        builder.HasIndex(x => x.Token).IsUnique().HasDatabaseName("UX_DeviceTokens_Token");
    }
}
