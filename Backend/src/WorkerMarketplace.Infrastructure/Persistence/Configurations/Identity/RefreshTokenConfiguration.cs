using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Identity;

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        IdentityTables.AppendOnly(builder, "RefreshTokens");
        builder.HasKey(x => x.Id);
        builder.HasOne<UserSession>().WithMany().HasForeignKey(x => x.SessionId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        builder.HasOne<RefreshToken>().WithMany().HasForeignKey(x => x.ReplacedByTokenId);
        builder.Property(x => x.TokenHash).HasColumnType("varbinary(32)");
        builder.HasIndex(x => x.TokenHash).IsUnique().HasDatabaseName("UX_RefreshTokens_TokenHash");
        builder.HasIndex(x => x.FamilyId).HasDatabaseName("IX_RefreshTokens_FamilyId");
    }
}
