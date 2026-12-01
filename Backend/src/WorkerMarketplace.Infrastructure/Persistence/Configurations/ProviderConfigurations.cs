using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Files;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations;

// Table mappings for schema "prv" (SCHEMA_TABLES §5) needed for provider sign-up. Days off, payout accounts and company
// invitations arrive with their steps.

internal static class Prv
{
    public const string Schema = "prv";
}

internal sealed class ProviderConfiguration : IEntityTypeConfiguration<Provider>
{
    public void Configure(EntityTypeBuilder<Provider> b)
    {
        b.ToTable("Providers", Prv.Schema, t =>
        {
            t.HasEnumCheck<ProviderType>(nameof(Provider.Type));
            t.HasEnumCheck<ProviderStatus>(nameof(Provider.Status));
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.PublicId).ValueGeneratedNever();
        b.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_Providers_PublicId");
        b.Property(x => x.Type).IsEnumText();
        b.Property(x => x.Status).IsEnumText();
        b.HasOne<User>().WithMany().HasForeignKey(x => x.OwnerUserId);
        b.Property(x => x.DisplayName).HasMaxLength(150);
        b.Property(x => x.RatingAverage).HasPrecision(3, 2);
        b.Property(x => x.RatingCount).HasDefaultValue(0);
        b.Property(x => x.CompletedJobCount).HasDefaultValue(0);
        b.HasOne<StoredFile>().WithMany().HasForeignKey(x => x.ProfilePhotoFileId);
        b.Property(x => x.BioEn).HasMaxLength(500);
        b.Property(x => x.BioNe).HasMaxLength(500);
        b.Property(x => x.RowVersion).IsRowVersion();
        // One individual provider per person.
        b.HasIndex(x => x.OwnerUserId, "UX_Providers_OwnerUserId_Individual").IsUnique().HasFilter("[Type] = 'Individual'");
        b.HasIndex(x => new { x.Status, x.Type }, "IX_Providers_Status_Type")
            .IncludeProperties(x => new { x.RatingAverage, x.RatingCount, x.CompletedJobCount });
    }
}

internal sealed class WorkerProfileConfiguration : IEntityTypeConfiguration<WorkerProfile>
{
    public void Configure(EntityTypeBuilder<WorkerProfile> b)
    {
        b.ToTable("WorkerProfiles", Prv.Schema);
        b.HasKey(x => x.UserId);
        b.Property(x => x.UserId).ValueGeneratedNever();
        b.HasOne<User>().WithOne().HasForeignKey<WorkerProfile>(x => x.UserId);
        b.Property(x => x.LegalFullName).HasMaxLength(150);
        b.Property(x => x.Gender).IsCode(20);
        b.Property(x => x.AddressText).HasMaxLength(300);
        b.HasOne<Ward>().WithMany().HasForeignKey(x => x.HomeWardId);
        b.Property(x => x.EmergencyContactName).HasMaxLength(150);
        b.Property(x => x.EmergencyContactPhone).IsCode(15);
        b.Property(x => x.EmergencyContactRelation).HasMaxLength(50);
        b.Property(x => x.RowVersion).IsRowVersion();
    }
}

internal sealed class CompanyProfileConfiguration : IEntityTypeConfiguration<CompanyProfile>
{
    public void Configure(EntityTypeBuilder<CompanyProfile> b)
    {
        // A trigger makes sure the provider is a company (SCHEMA_TABLES §5).
        b.ToTable("CompanyProfiles", Prv.Schema, t => t.HasTrigger("TR_CompanyProfiles_CompanyOnly"));
        b.HasKey(x => x.ProviderId);
        b.Property(x => x.ProviderId).ValueGeneratedNever();
        b.HasOne<Provider>().WithOne().HasForeignKey<CompanyProfile>(x => x.ProviderId);
        b.Property(x => x.LegalName).HasMaxLength(200);
        b.Property(x => x.TradeName).HasMaxLength(150);
        b.Property(x => x.RegistrationNo).IsCode(50);
        b.HasIndex(x => x.RegistrationNo).IsUnique().HasDatabaseName("UX_CompanyProfiles_RegistrationNo");
        b.Property(x => x.PanVatNo).IsCode(20);
        b.HasIndex(x => x.PanVatNo).IsUnique().HasDatabaseName("UX_CompanyProfiles_PanVatNo");
        b.Property(x => x.OfficeAddressText).HasMaxLength(300);
        b.HasOne<Ward>().WithMany().HasForeignKey(x => x.OfficeWardId);
        b.Property(x => x.ContactPhone).IsCode(15);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.RepresentativeUserId);
        b.Property(x => x.RepresentativeTitle).HasMaxLength(100);
        b.Property(x => x.Email).HasMaxLength(256);
        b.Property(x => x.RowVersion).IsRowVersion();
    }
}

internal sealed class CompanyMemberConfiguration : IEntityTypeConfiguration<CompanyMember>
{
    public void Configure(EntityTypeBuilder<CompanyMember> b)
    {
        b.ToTable("CompanyMembers", Prv.Schema, t =>
        {
            t.HasEnumCheck<MemberRole>(nameof(CompanyMember.MemberRole));
            t.HasEnumCheck<MemberStatus>(nameof(CompanyMember.Status));
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.PublicId).ValueGeneratedNever();
        b.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_CompanyMembers_PublicId");
        b.HasOne<Provider>().WithMany().HasForeignKey(x => x.CompanyProviderId);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.DeactivatedByUserId);
        b.Property(x => x.MemberRole).IsEnumText();
        b.Property(x => x.Status).IsEnumText();
        b.Property(x => x.RowVersion).IsRowVersion();
        // One active company per person (FR-COM-010).
        b.HasIndex(x => x.UserId, "UX_CompanyMembers_UserId_Active").IsUnique().HasFilter("[Status] = 'Active'");
    }
}

internal sealed class ProviderApplicationConfiguration : IEntityTypeConfiguration<ProviderApplication>
{
    public void Configure(EntityTypeBuilder<ProviderApplication> b)
    {
        b.ToTable("ProviderApplications", Prv.Schema, t =>
        {
            t.HasEnumCheck<ApplicationType>(nameof(ProviderApplication.Type));
            t.HasEnumCheck<ApplicationStatus>(nameof(ProviderApplication.Status));
            t.HasCheck(nameof(ProviderApplication.DecisionNote),
                "[Status] NOT IN ('Rejected', 'ChangesRequested') OR [DecisionNote] IS NOT NULL");
            t.HasCheck(nameof(ProviderApplication.DraftJson), "[DraftJson] IS NULL OR ISJSON([DraftJson]) = 1");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.PublicId).ValueGeneratedNever();
        b.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_ProviderApplications_PublicId");
        b.Property(x => x.Type).IsEnumText();
        b.Property(x => x.Status).IsEnumText();
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ApplicantUserId);
        b.HasOne<Provider>().WithMany().HasForeignKey(x => x.ProviderId);
        b.HasOne<Provider>().WithMany().HasForeignKey(x => x.CompanyProviderId);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ReviewedByUserId);
        b.HasOne<ProviderApplication>().WithMany().HasForeignKey(x => x.PreviousApplicationId);
        b.Property(x => x.CurrentStep).IsCode(30);
        b.Property(x => x.DecisionNote).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.Status, x.SubmittedAtUtc }).HasDatabaseName("IX_ProviderApplications_Status_SubmittedAt");
        b.HasIndex(x => new { x.ApplicantUserId, x.Type }).HasDatabaseName("IX_ProviderApplications_ApplicantUserId_Type");
    }
}

internal sealed class KycDocumentConfiguration : IEntityTypeConfiguration<KycDocument>
{
    public void Configure(EntityTypeBuilder<KycDocument> b)
    {
        b.ToTable("KycDocuments", Prv.Schema, t =>
        {
            t.HasEnumCheck<KycDocumentType>(nameof(KycDocument.DocumentType));
            t.HasEnumCheck<KycReviewStatus>(nameof(KycDocument.ReviewStatus));
        });
        b.HasKey(x => x.Id);
        b.HasOne<ProviderApplication>().WithMany().HasForeignKey(x => x.ApplicationId);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.OwnerUserId);
        b.HasOne<StoredFile>().WithMany().HasForeignKey(x => x.FileId);
        b.HasOne<District>().WithMany().HasForeignKey(x => x.IssueDistrictId);
        b.Property(x => x.DocumentType).IsEnumText();
        b.Property(x => x.ReviewStatus).IsEnumText();
        b.Property(x => x.DocumentNumber).HasMaxLength(50);
        b.Property(x => x.IsActive).HasDefaultValue(true);
    }
}

internal sealed class ApplicationCheckConfiguration : IEntityTypeConfiguration<ApplicationCheck>
{
    public void Configure(EntityTypeBuilder<ApplicationCheck> b)
    {
        b.ToTable("ApplicationChecks", Prv.Schema, t => t.HasTrigger(AppendOnlyTables.Get(Prv.Schema, "ApplicationChecks").TriggerName));
        b.HasKey(x => x.Id);
        b.HasOne<ProviderApplication>().WithMany().HasForeignKey(x => x.ApplicationId);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.CheckedByUserId);
        b.Property(x => x.CheckCode).IsCode(50);
        b.Property(x => x.Note).HasMaxLength(500);
    }
}

internal sealed class ProviderBadgeConfiguration : IEntityTypeConfiguration<ProviderBadge>
{
    public void Configure(EntityTypeBuilder<ProviderBadge> b)
    {
        b.ToTable("ProviderBadges", Prv.Schema, t =>
        {
            t.HasEnumCheck<BadgeType>(nameof(ProviderBadge.Badge));
            t.HasCheck(nameof(ProviderBadge.CategoryId), "[Badge] <> 'SkillChecked' OR [CategoryId] IS NOT NULL");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.PublicId).ValueGeneratedNever();
        b.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_ProviderBadges_PublicId");
        b.HasOne<Provider>().WithMany().HasForeignKey(x => x.ProviderId);
        b.HasOne<ServiceCategory>().WithMany().HasForeignKey(x => x.CategoryId);
        b.Property(x => x.Badge).IsEnumText();
        b.Property(x => x.EvidenceNote).HasMaxLength(500);
        b.HasIndex(x => new { x.ProviderId, x.Badge, x.CategoryId }, "UX_ProviderBadges_Current").IsUnique()
            .HasFilter("[RevokedAt] IS NULL");
    }
}

internal sealed class ProviderServiceConfiguration : IEntityTypeConfiguration<ProviderService>
{
    public void Configure(EntityTypeBuilder<ProviderService> b)
    {
        b.ToTable("ProviderServices", Prv.Schema, t =>
        {
            t.IsTemporal(h =>
            {
                h.HasPeriodStart("ValidFromUtc");
                h.HasPeriodEnd("ValidToUtc");
                h.UseHistoryTable("ProviderServicesHistory", Prv.Schema);
            });
            t.HasEnumCheck<RateStatus>(nameof(ProviderService.RateStatus));
        });
        b.Property<DateTime>("ValidFromUtc").HasColumnType("datetime2").HasConversion((ValueConverter?)null);
        b.Property<DateTime>("ValidToUtc").HasColumnType("datetime2").HasConversion((ValueConverter?)null);
        b.HasKey(x => new { x.ProviderId, x.ServiceId });
        b.HasOne<Provider>().WithMany().HasForeignKey(x => x.ProviderId);
        b.HasOne<Service>().WithMany().HasForeignKey(x => x.ServiceId);
        b.Property(x => x.Rate).HasPrecision(18, 2);
        b.Property(x => x.RateStatus).IsEnumText();
        b.Property(x => x.RowVersion).IsRowVersion();
    }
}

internal sealed class ProviderServiceAreaConfiguration : IEntityTypeConfiguration<ProviderServiceArea>
{
    public void Configure(EntityTypeBuilder<ProviderServiceArea> b)
    {
        b.ToTable("ProviderServiceAreas", Prv.Schema);
        b.HasKey(x => new { x.ProviderId, x.WardId });
        b.HasOne<Provider>().WithMany().HasForeignKey(x => x.ProviderId);
        b.HasOne<Ward>().WithMany().HasForeignKey(x => x.WardId);
        // Matching by area (FR-SRC-002).
        b.Property(x => x.IsActive).HasDefaultValue(true);
        b.HasIndex(x => x.WardId, "IX_ProviderServiceAreas_WardId").IncludeProperties(x => new { x.ProviderId, x.IsActive });
    }
}

internal sealed class AvailabilityRuleConfiguration : IEntityTypeConfiguration<AvailabilityRule>
{
    public void Configure(EntityTypeBuilder<AvailabilityRule> b)
    {
        b.ToTable("AvailabilityRules", Prv.Schema, t =>
        {
            t.HasCheck(nameof(AvailabilityRule.DayOfWeek), "[DayOfWeek] BETWEEN 0 AND 6");
            t.HasCheckConstraint("CK_AvailabilityRules_StartBeforeEnd", "[StartLocalTime] < [EndLocalTime]");
        });
        b.HasKey(x => x.Id);
        b.HasOne<Provider>().WithMany().HasForeignKey(x => x.ProviderId);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.MemberUserId);
        b.Property(x => x.StartLocalTime).HasColumnType("time(0)");
        b.Property(x => x.EndLocalTime).HasColumnType("time(0)");
        b.Property(x => x.IsActive).HasDefaultValue(true);
        b.HasIndex(x => new { x.ProviderId, x.DayOfWeek }).HasDatabaseName("IX_AvailabilityRules_ProviderId_DayOfWeek");
    }
}

internal sealed class DayOffConfiguration : IEntityTypeConfiguration<DayOff>
{
    public void Configure(EntityTypeBuilder<DayOff> b)
    {
        b.ToTable("DaysOff", Prv.Schema);
        b.HasKey(x => x.Id);
        b.Property(x => x.PublicId).ValueGeneratedNever();
        b.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_DaysOff_PublicId");
        b.HasOne<Provider>().WithMany().HasForeignKey(x => x.ProviderId);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.MemberUserId);
        b.Property(x => x.Note).HasMaxLength(200);
        b.Property(x => x.IsActive).HasDefaultValue(true);
        // One row per person (or company) and date; removed rows are hidden and re-used when the date is added again.
        // No filter: rows without a member (individuals, company closed days) must be unique too.
        b.HasIndex(x => new { x.ProviderId, x.MemberUserId, x.LocalDate }).IsUnique().HasDatabaseName("UX_DaysOff_ProviderId_MemberUserId_LocalDate")
            .HasFilter(null);
    }
}
