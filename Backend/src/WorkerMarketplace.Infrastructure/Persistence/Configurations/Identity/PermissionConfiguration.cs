using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Identity;

internal sealed class PermissionConfiguration : IEntityTypeConfiguration<Permission>
{
    /// <summary>Staff permissions. The position in this list is the fixed Id, so new ones go at the end.</summary>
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

    public void Configure(EntityTypeBuilder<Permission> builder)
    {
        builder.ToTable("Permissions", IdentityTables.Schema);
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Code).IsCode(50);
        builder.HasIndex(x => x.Code).IsUnique().HasDatabaseName("UX_Permissions_Code");
        builder.Property(x => x.Description).HasMaxLength(200);

        builder.HasData(Seed.Select((permission, index) => new Permission
        {
            Id = (short)(index + 1),
            Code = permission.Code,
            Description = permission.Description,
            CreatedAt = ModelHelpers.SeedTimeUtc,
        }));
    }
}
