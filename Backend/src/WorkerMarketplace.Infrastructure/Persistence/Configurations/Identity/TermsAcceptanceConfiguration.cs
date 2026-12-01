using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Identity;

internal sealed class TermsAcceptanceConfiguration : IEntityTypeConfiguration<TermsAcceptance>
{
    public void Configure(EntityTypeBuilder<TermsAcceptance> builder)
    {
        IdentityTables.AppendOnly(builder, "TermsAcceptances",
            t => t.HasEnumCheck<TermsDocumentType>(nameof(TermsAcceptance.DocumentType)));
        builder.HasKey(x => x.Id);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        builder.Property(x => x.DocumentType).IsEnumText();
        builder.Property(x => x.DocumentVersion).IsCode(20);
        builder.Property(x => x.IpAddress).IsCode(45);
    }
}
