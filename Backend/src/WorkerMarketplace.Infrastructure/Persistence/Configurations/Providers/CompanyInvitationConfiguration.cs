using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Providers;

internal sealed class CompanyInvitationConfiguration : IEntityTypeConfiguration<CompanyInvitation>
{
    public void Configure(EntityTypeBuilder<CompanyInvitation> builder)
    {
        builder.ToTable("CompanyInvitations", ProviderTables.Schema, t =>
        {
            t.HasEnumCheck<InvitationStatus>(nameof(CompanyInvitation.Status));
            t.HasCheckConstraint("CK_CompanyInvitations_AcceptedHasUser",
                "[Status] <> 'Accepted' OR ([AcceptedByUserId] IS NOT NULL AND [AcceptedAt] IS NOT NULL)");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PublicId).ValueGeneratedNever();
        builder.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_CompanyInvitations_PublicId");
        builder.HasOne<Provider>().WithMany().HasForeignKey(x => x.CompanyProviderId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.AcceptedByUserId);
        builder.Property(x => x.PhoneNumber).HasMaxLength(15).IsUnicode(false);
        builder.Property(x => x.DisplayName).HasMaxLength(150);
        builder.Property(x => x.TokenHash).HasColumnType("varbinary(32)");
        builder.Property(x => x.Status).IsEnumText();

        builder.HasIndex(x => x.TokenHash).IsUnique().HasDatabaseName("UX_CompanyInvitations_TokenHash");
        builder.HasIndex(x => new { x.CompanyProviderId, x.Status })
            .HasDatabaseName("IX_CompanyInvitations_CompanyProviderId_Status");

        // An invitee's pending invitations are found by phone (for the in-app banner).
        builder.HasIndex(x => new { x.PhoneNumber, x.Status })
            .HasDatabaseName("IX_CompanyInvitations_PhoneNumber_Status");

        // A company has at most one pending invitation per phone number, even if two admins invite at once.
        builder.HasIndex(x => new { x.CompanyProviderId, x.PhoneNumber })
            .IsUnique()
            .HasFilter("[Status] = 'Pending'")
            .HasDatabaseName("UX_CompanyInvitations_CompanyProviderId_PhoneNumber_Pending");
    }
}
