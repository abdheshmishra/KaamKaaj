using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Providers;

internal sealed class CompanyProfileConfiguration : IEntityTypeConfiguration<CompanyProfile>
{
    public void Configure(EntityTypeBuilder<CompanyProfile> builder)
    {
        // A database trigger makes sure the provider is a company.
        builder.ToTable("CompanyProfiles", ProviderTables.Schema, t => t.HasTrigger("TR_CompanyProfiles_CompanyOnly"));
        builder.HasKey(x => x.ProviderId);
        builder.Property(x => x.ProviderId).ValueGeneratedNever();
        builder.HasOne<Provider>().WithOne().HasForeignKey<CompanyProfile>(x => x.ProviderId);
        builder.Property(x => x.LegalName).HasMaxLength(200);
        builder.Property(x => x.TradeName).HasMaxLength(150);
        builder.Property(x => x.RegistrationNo).IsCode(50);
        builder.HasIndex(x => x.RegistrationNo).IsUnique().HasDatabaseName("UX_CompanyProfiles_RegistrationNo");
        builder.Property(x => x.PanVatNo).IsCode(20);
        builder.HasIndex(x => x.PanVatNo).IsUnique().HasDatabaseName("UX_CompanyProfiles_PanVatNo");
        builder.Property(x => x.OfficeAddressText).HasMaxLength(300);
        builder.HasOne<Ward>().WithMany().HasForeignKey(x => x.OfficeWardId);
        builder.Property(x => x.ContactPhone).IsCode(15);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.RepresentativeUserId);
        builder.Property(x => x.RepresentativeTitle).HasMaxLength(100);
        builder.Property(x => x.Email).HasMaxLength(256);
        builder.Property(x => x.RowVersion).IsRowVersion();
    }
}
