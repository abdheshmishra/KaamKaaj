using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations;

// Table mappings for schema "idn" (SCHEMA_TABLES §1).

internal static class Idn
{
    public const string Schema = "idn";

    /// <summary>Maps an append-only table and declares its trigger (EF then avoids SQL that triggers break).</summary>
    public static void AppendOnly<T>(EntityTypeBuilder<T> builder, string table, Action<TableBuilder<T>>? configure = null)
        where T : class =>
        builder.ToTable(table, Schema, t =>
        {
            t.HasTrigger(AppendOnlyTables.Get(Schema, table).TriggerName);
            configure?.Invoke(t);
        });
}

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> b)
    {
        b.ToTable("Users", Idn.Schema, t =>
        {
            t.HasEnumCheck<UserStatus>(nameof(User.Status));
            t.HasCheck(nameof(User.PreferredLanguage), ModelHelpers.InList(nameof(User.PreferredLanguage), IdentityCodes.Languages));
            t.HasCheck(nameof(User.Email), "[IsStaff] = 0 OR [Email] IS NOT NULL");
            t.HasCheck(nameof(User.PasswordHash), "[IsStaff] = 1 OR [PasswordHash] IS NULL");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.PublicId).ValueGeneratedNever();
        b.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_Users_PublicId");

        b.Property(x => x.PhoneNumber).IsCode(15);
        // A staff member's phone may also have a separate customer account (T-18).
        // Two separate indexes on the same column, so each needs its own name in HasIndex.
        b.HasIndex(x => x.PhoneNumber, "UX_Users_PhoneNumber_NonStaff").IsUnique()
            .HasFilter("[PhoneNumber] IS NOT NULL AND [IsStaff] = 0");
        b.HasIndex(x => x.PhoneNumber, "UX_Users_PhoneNumber_Staff").IsUnique()
            .HasFilter("[PhoneNumber] IS NOT NULL AND [IsStaff] = 1");

        b.Property(x => x.FullName).HasMaxLength(150);
        b.Property(x => x.Email).HasMaxLength(256);
        b.HasIndex(x => x.Email).IsUnique().HasDatabaseName("UX_Users_Email").HasFilter("[Email] IS NOT NULL");
        b.Property(x => x.PreferredLanguage).HasColumnType("char(2)").HasDefaultValue("en");
        b.Property(x => x.Status).IsEnumText();
        b.HasIndex(x => x.Status).HasDatabaseName("IX_Users_Status");
        b.Property(x => x.PasswordHash).HasMaxLength(256);
        b.Property(x => x.FailedLoginCount).HasDefaultValue((byte)0);
        b.Property(x => x.RowVersion).IsRowVersion();
    }
}

internal sealed class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> b)
    {
        b.ToTable("Roles", Idn.Schema);
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasConversion<short>().ValueGeneratedNever();
        b.Property(x => x.Code).IsCode(30);
        b.HasIndex(x => x.Code).IsUnique().HasDatabaseName("UX_Roles_Code");
        b.Property(x => x.Name).HasMaxLength(60);

        b.HasData(
            new Role { Id = RoleId.Customer, Code = "Customer", Name = "Customer" },
            new Role { Id = RoleId.IndividualWorker, Code = "IndividualWorker", Name = "Individual worker" },
            new Role { Id = RoleId.CompanyAdmin, Code = "CompanyAdmin", Name = "Company admin" },
            new Role { Id = RoleId.CompanyMember, Code = "CompanyMember", Name = "Company team member" },
            new Role { Id = RoleId.Admin, Code = "Admin", Name = "Admin" },
            new Role { Id = RoleId.SupportAgent, Code = "SupportAgent", Name = "Support agent" });
    }
}

internal sealed class UserRoleConfiguration : IEntityTypeConfiguration<UserRole>
{
    public void Configure(EntityTypeBuilder<UserRole> b)
    {
        b.ToTable("UserRoles", Idn.Schema);
        b.HasKey(x => new { x.UserId, x.RoleId });
        b.Property(x => x.RoleId).HasConversion<short>();
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        b.HasOne<Role>().WithMany().HasForeignKey(x => x.RoleId);
    }
}

internal sealed class PermissionConfiguration : IEntityTypeConfiguration<Permission>
{
    /// <summary>Staff permissions in the order listed in SCHEMA_TABLES; the position is the fixed Id.</summary>
    public static readonly (string Code, string Description)[] Seed =
    [
        ("dashboard.view", "View the admin dashboard"),
        ("kyc.review", "Review provider applications and identity documents"),
        ("catalog.manage", "Manage categories and services"),
        ("pricing.manage", "Manage price ranges and commission rules"),
        ("users.view", "View user accounts"),
        ("users.restrict", "Restrict, suspend or reactivate user accounts"),
        ("bookings.view", "View all bookings"),
        ("bookings.cancel", "Cancel bookings on behalf of users"),
        ("bookings.complete-manual", "Complete a booking manually"),
        ("disputes.view", "View disputes"),
        ("disputes.resolve", "Resolve disputes"),
        ("refunds.approve", "Approve refunds"),
        ("payments.view", "View payments"),
        ("payments.reconcile", "Reconcile payments with the payment provider"),
        ("payouts.manage", "Manage provider payouts"),
        ("fraud.manage", "Manage fraud flags"),
        ("reviews.moderate", "Moderate reviews"),
        ("reports.view", "View reports"),
        ("audit.view", "View the audit log"),
        ("settings.manage", "Change system settings"),
        ("staff.manage", "Manage staff accounts and their permissions"),
        ("cases.assign", "Assign support cases to agents"),
        ("cases.assigned", "Work on support cases assigned to them"),
        ("bookings.view-limited", "View limited booking details for an assigned case"),
        ("chat.read-for-assigned-case", "Read the booking chat for an assigned case"),
    ];

    public void Configure(EntityTypeBuilder<Permission> b)
    {
        b.ToTable("Permissions", Idn.Schema);
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Code).IsCode(50);
        b.HasIndex(x => x.Code).IsUnique().HasDatabaseName("UX_Permissions_Code");
        b.Property(x => x.Description).HasMaxLength(200);

        b.HasData(Seed.Select((p, i) => new Permission
        {
            Id = (short)(i + 1),
            Code = p.Code,
            Description = p.Description,
            CreatedAtUtc = ModelHelpers.SeedTimeUtc,
        }));
    }
}

internal sealed class StaffPermissionConfiguration : IEntityTypeConfiguration<StaffPermission>
{
    public void Configure(EntityTypeBuilder<StaffPermission> b)
    {
        Idn.AppendOnly(b, "StaffPermissions",
            t => t.HasCheck(nameof(StaffPermission.GrantedByUserId), "[GrantedByUserId] <> [UserId]"));
        b.HasKey(x => x.Id);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        b.HasOne<Permission>().WithMany().HasForeignKey(x => x.PermissionId);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.GrantedByUserId);
        b.HasIndex(x => new { x.UserId, x.PermissionId }).IsUnique()
            .HasDatabaseName("UX_StaffPermissions_UserId_PermissionId_Active")
            .HasFilter("[RevokedAtUtc] IS NULL");
    }
}

internal sealed class OtpRequestConfiguration : IEntityTypeConfiguration<OtpRequest>
{
    public void Configure(EntityTypeBuilder<OtpRequest> b)
    {
        Idn.AppendOnly(b, "OtpRequests", t => t.HasEnumCheck<OtpPurpose>(nameof(OtpRequest.Purpose)));
        b.HasKey(x => x.Id);
        b.Property(x => x.PhoneNumber).IsCode(15);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        b.Property(x => x.Purpose).IsEnumText();
        b.Property(x => x.CodeHash).HasColumnType("varbinary(32)");
        b.Property(x => x.AttemptCount).HasDefaultValue((byte)0);
        b.Property(x => x.MaxAttempts).HasDefaultValue((byte)5);
        b.Property(x => x.RequestIp).IsCode(45);
        b.Property(x => x.DeviceId).IsCode(64);
        // Rate limits and "latest active code" lookup.
        b.HasIndex(x => new { x.PhoneNumber, x.Purpose, x.CreatedAtUtc })
            .IsDescending(false, false, true)
            .HasDatabaseName("IX_OtpRequests_PhoneNumber_Purpose_CreatedAtUtc");
    }
}

internal sealed class StaffPasswordLinkConfiguration : IEntityTypeConfiguration<StaffPasswordLink>
{
    public void Configure(EntityTypeBuilder<StaffPasswordLink> b)
    {
        b.ToTable("StaffPasswordLinks", Idn.Schema, t => t.HasEnumCheck<StaffPasswordLinkPurpose>(nameof(StaffPasswordLink.Purpose)));
        b.HasKey(x => x.Id);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.IssuedByUserId);
        b.Property(x => x.Purpose).IsEnumText();
        b.Property(x => x.TokenHash).HasColumnType("varbinary(32)");
        b.HasIndex(x => x.TokenHash).IsUnique().HasDatabaseName("UX_StaffPasswordLinks_TokenHash");
    }
}

internal sealed class UserSessionConfiguration : IEntityTypeConfiguration<UserSession>
{
    public void Configure(EntityTypeBuilder<UserSession> b)
    {
        b.ToTable("UserSessions", Idn.Schema, t => t.HasEnumCheck<ClientApp>(nameof(UserSession.App)));
        b.HasKey(x => x.Id);
        b.Property(x => x.PublicId).ValueGeneratedNever();
        b.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_UserSessions_PublicId");
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        b.Property(x => x.ActiveRoleId).HasConversion<short>();
        b.HasOne<Role>().WithMany().HasForeignKey(x => x.ActiveRoleId);
        b.Property(x => x.App).IsEnumText();
        b.Property(x => x.DeviceName).HasMaxLength(100);
        b.Property(x => x.Platform).IsCode(20);
        b.Property(x => x.RevokedReason).IsCode(30);
        b.HasIndex(x => new { x.UserId, x.RevokedAtUtc }).HasDatabaseName("IX_UserSessions_UserId_RevokedAtUtc");
    }
}

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> b)
    {
        Idn.AppendOnly(b, "RefreshTokens");
        b.HasKey(x => x.Id);
        b.HasOne<UserSession>().WithMany().HasForeignKey(x => x.SessionId);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        b.HasOne<RefreshToken>().WithMany().HasForeignKey(x => x.ReplacedByTokenId);
        b.Property(x => x.TokenHash).HasColumnType("varbinary(32)");
        b.HasIndex(x => x.TokenHash).IsUnique().HasDatabaseName("UX_RefreshTokens_TokenHash");
        b.HasIndex(x => x.FamilyId).HasDatabaseName("IX_RefreshTokens_FamilyId");
    }
}

internal sealed class TermsAcceptanceConfiguration : IEntityTypeConfiguration<TermsAcceptance>
{
    public void Configure(EntityTypeBuilder<TermsAcceptance> b)
    {
        Idn.AppendOnly(b, "TermsAcceptances",
            t => t.HasEnumCheck<TermsDocumentType>(nameof(TermsAcceptance.DocumentType)));
        b.HasKey(x => x.Id);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        b.Property(x => x.DocumentType).IsEnumText();
        b.Property(x => x.DocumentVersion).IsCode(20);
        b.Property(x => x.IpAddress).IsCode(45);
    }
}

internal sealed class DeviceTokenConfiguration : IEntityTypeConfiguration<DeviceToken>
{
    public void Configure(EntityTypeBuilder<DeviceToken> b)
    {
        b.ToTable("DeviceTokens", Idn.Schema, t =>
        {
            t.HasEnumCheck<ClientApp>(nameof(DeviceToken.App));
            t.HasCheck(nameof(DeviceToken.Platform), ModelHelpers.InList(nameof(DeviceToken.Platform), IdentityCodes.DevicePlatforms));
        });
        b.HasKey(x => x.Id);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        b.HasOne<UserSession>().WithMany().HasForeignKey(x => x.SessionId);
        b.Property(x => x.App).IsEnumText();
        b.Property(x => x.Platform).IsCode(20);
        b.Property(x => x.Token).IsCode(512);
        b.HasIndex(x => x.Token).IsUnique().HasDatabaseName("UX_DeviceTokens_Token");
    }
}

internal sealed class NotificationPreferenceConfiguration : IEntityTypeConfiguration<NotificationPreference>
{
    public void Configure(EntityTypeBuilder<NotificationPreference> b)
    {
        b.ToTable("NotificationPreferences", Idn.Schema);
        b.HasKey(x => x.UserId);
        b.Property(x => x.UserId).ValueGeneratedNever();
        b.HasOne<User>().WithOne().HasForeignKey<NotificationPreference>(x => x.UserId);
        b.Property(x => x.MarketingOptIn).HasDefaultValue(false);
    }
}
