using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Trust;

internal sealed class AccountRestrictionConfiguration : IEntityTypeConfiguration<AccountRestriction>
{
    public void Configure(EntityTypeBuilder<AccountRestriction> builder)
    {
        builder.ToTable("AccountRestrictions", TrustTables.Schema, t =>
        {
            t.HasEnumCheck<RestrictionLevel>(nameof(AccountRestriction.Level));
            t.HasCheck("Lifted", "([LiftedAt] IS NULL AND [LiftedByUserId] IS NULL) OR [LiftedAt] IS NOT NULL");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PublicId).ValueGeneratedNever();
        builder.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_AccountRestrictions_PublicId");
        builder.Property(x => x.Level).IsEnumText();
        builder.Property(x => x.Note).HasMaxLength(1000);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.LiftedByUserId);
        builder.HasOne<ReasonCode>().WithMany().HasForeignKey(x => x.ReasonCodeId);

        // At most one restriction in force per account.
        builder.HasIndex(x => x.UserId).IsUnique().HasFilter("[LiftedAt] IS NULL")
            .HasDatabaseName("UX_AccountRestrictions_UserId_Current");
        builder.HasIndex(x => new { x.UserId, x.StartsAt }).HasDatabaseName("IX_AccountRestrictions_UserId_StartsAt");
    }
}
