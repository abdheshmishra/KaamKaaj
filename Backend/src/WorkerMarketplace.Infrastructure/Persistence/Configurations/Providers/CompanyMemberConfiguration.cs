using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Providers;

internal sealed class CompanyMemberConfiguration : IEntityTypeConfiguration<CompanyMember>
{
    public void Configure(EntityTypeBuilder<CompanyMember> builder)
    {
        builder.ToTable("CompanyMembers", ProviderTables.Schema, t =>
        {
            t.HasEnumCheck<MemberRole>(nameof(CompanyMember.MemberRole));
            t.HasEnumCheck<MemberStatus>(nameof(CompanyMember.Status));
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PublicId).ValueGeneratedNever();
        builder.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_CompanyMembers_PublicId");
        builder.HasOne<Provider>().WithMany().HasForeignKey(x => x.CompanyProviderId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.DeactivatedByUserId);
        builder.Property(x => x.MemberRole).IsEnumText();
        builder.Property(x => x.Status).IsEnumText();
        builder.Property(x => x.RowVersion).IsRowVersion();

        // One active company per person.
        builder.HasIndex(x => x.UserId, "UX_CompanyMembers_UserId_Active")
            .IsUnique()
            .HasFilter("[Status] = 'Active'");
    }
}
