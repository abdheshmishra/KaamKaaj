using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Trust;

internal sealed class SupportCaseConfiguration : IEntityTypeConfiguration<SupportCase>
{
    public void Configure(EntityTypeBuilder<SupportCase> builder)
    {
        builder.ToTable("Cases", TrustTables.Schema, t =>
        {
            t.HasEnumCheck<CaseType>(nameof(SupportCase.Type));
            t.HasEnumCheck<CaseStatus>(nameof(SupportCase.Status));
            t.HasCheck(nameof(SupportCase.RaisedByRole),
                ModelHelpers.InList(nameof(SupportCase.RaisedByRole), ActorRoles.All));

            // Only a support contact may be without a booking, and it never has one.
            t.HasCheck("Booking", "([Type] = 'ContactSupport' AND [BookingId] IS NULL) "
                                  + "OR ([Type] <> 'ContactSupport' AND [BookingId] IS NOT NULL)");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PublicId).ValueGeneratedNever();
        builder.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_Cases_PublicId");
        builder.Property(x => x.CaseNumber).IsCode(20);
        builder.HasIndex(x => x.CaseNumber).IsUnique().HasDatabaseName("UX_Cases_CaseNumber");
        builder.Property(x => x.Type).IsEnumText();
        builder.Property(x => x.Status).IsEnumText();
        builder.Property(x => x.RaisedByRole).IsCode(30);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasOne<ReasonCode>().WithMany().HasForeignKey(x => x.CategoryReasonCodeId);
        builder.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.RaisedByUserId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.AgainstUserId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.AssignedToUserId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.AssignedByUserId);
        builder.HasIndex(x => new { x.Status, x.AssignedToUserId }).HasDatabaseName("IX_Cases_Status_AssignedToUserId");
        builder.HasIndex(x => x.BookingId).HasDatabaseName("IX_Cases_BookingId");
    }
}
