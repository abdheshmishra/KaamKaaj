using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Providers;

internal sealed class ProviderApplicationConfiguration : IEntityTypeConfiguration<ProviderApplication>
{
    public void Configure(EntityTypeBuilder<ProviderApplication> builder)
    {
        builder.ToTable("ProviderApplications", ProviderTables.Schema, t =>
        {
            t.HasEnumCheck<ApplicationType>(nameof(ProviderApplication.Type));
            t.HasEnumCheck<ApplicationStatus>(nameof(ProviderApplication.Status));
            t.HasCheck(nameof(ProviderApplication.DecisionNote),
                "[Status] NOT IN ('Rejected', 'ChangesRequested') OR [DecisionNote] IS NOT NULL");
            t.HasCheck(nameof(ProviderApplication.DraftJson), "[DraftJson] IS NULL OR ISJSON([DraftJson]) = 1");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PublicId).ValueGeneratedNever();
        builder.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_ProviderApplications_PublicId");
        builder.Property(x => x.Type).IsEnumText();
        builder.Property(x => x.Status).IsEnumText();
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.ApplicantUserId);
        builder.HasOne<Provider>().WithMany().HasForeignKey(x => x.ProviderId);
        builder.HasOne<Provider>().WithMany().HasForeignKey(x => x.CompanyProviderId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.ReviewedByUserId);
        builder.HasOne<ProviderApplication>().WithMany().HasForeignKey(x => x.PreviousApplicationId);
        builder.HasOne<ReasonCode>().WithMany().HasForeignKey(x => x.DecisionReasonCodeId);
        builder.Property(x => x.CurrentStep).IsCode(30);
        builder.Property(x => x.DecisionNote).HasMaxLength(1000);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.Status, x.SubmittedAt })
            .HasDatabaseName("IX_ProviderApplications_Status_SubmittedAt");
        builder.HasIndex(x => new { x.ApplicantUserId, x.Type })
            .HasDatabaseName("IX_ProviderApplications_ApplicantUserId_Type");
    }
}
