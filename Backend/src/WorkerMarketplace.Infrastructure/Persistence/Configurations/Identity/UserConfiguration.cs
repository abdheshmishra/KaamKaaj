using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Identity;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users", IdentityTables.Schema, t =>
        {
            t.HasEnumCheck<UserStatus>(nameof(User.Status));
            t.HasCheck(
                nameof(User.PreferredLanguage),
                ModelHelpers.InList(nameof(User.PreferredLanguage), IdentityCodes.Languages));
            t.HasCheck(nameof(User.Email), "[IsStaff] = 0 OR [Email] IS NOT NULL");
            t.HasCheck(nameof(User.PasswordHash), "[IsStaff] = 1 OR [PasswordHash] IS NULL");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PublicId).ValueGeneratedNever();
        builder.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_Users_PublicId");

        builder.Property(x => x.PhoneNumber).IsCode(15);
        // A staff member's phone number may also belong to a separate customer account, so the number is unique
        // among staff and among non-staff, but not across both.
        // Two separate indexes on the same column, so each needs its own name in HasIndex.
        builder.HasIndex(x => x.PhoneNumber, "UX_Users_PhoneNumber_NonStaff").IsUnique()
            .HasFilter("[PhoneNumber] IS NOT NULL AND [IsStaff] = 0");
        builder.HasIndex(x => x.PhoneNumber, "UX_Users_PhoneNumber_Staff").IsUnique()
            .HasFilter("[PhoneNumber] IS NOT NULL AND [IsStaff] = 1");

        builder.Property(x => x.FullName).HasMaxLength(150);
        builder.Property(x => x.Email).HasMaxLength(256);
        builder.HasIndex(x => x.Email)
            .IsUnique()
            .HasDatabaseName("UX_Users_Email")
            .HasFilter("[Email] IS NOT NULL");
        builder.Property(x => x.PreferredLanguage).HasColumnType("char(2)").HasDefaultValue("en");
        builder.Property(x => x.Status).IsEnumText();
        builder.HasIndex(x => x.Status).HasDatabaseName("IX_Users_Status");
        builder.Property(x => x.PasswordHash).HasMaxLength(256);
        builder.Property(x => x.FailedLoginCount).HasDefaultValue((byte)0);
        builder.Property(x => x.RowVersion).IsRowVersion();
    }
}
