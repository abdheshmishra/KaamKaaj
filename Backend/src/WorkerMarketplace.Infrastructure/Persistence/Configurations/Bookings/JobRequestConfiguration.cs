using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Customers;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Quotes;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Bookings;

internal sealed class JobRequestConfiguration : IEntityTypeConfiguration<JobRequest>
{
    public void Configure(EntityTypeBuilder<JobRequest> builder)
    {
        builder.ToTable("JobRequests", BookingTables.Schema, t =>
        {
            t.HasEnumCheck<JobRequestStatus>(nameof(JobRequest.Status));
            t.HasEnumCheck<PreferredTimeOfDay>(nameof(JobRequest.PreferredTimeOfDay));
            t.HasCheck("Budget", "[BudgetMin] IS NULL OR [BudgetMax] IS NULL OR [BudgetMin] <= [BudgetMax]");
            t.HasCheck("Window",
                "[PreferredFrom] IS NULL OR [PreferredTo] IS NULL OR [PreferredFrom] <= [PreferredTo]");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PublicId).ValueGeneratedNever();
        builder.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_JobRequests_PublicId");
        builder.Property(x => x.Description).HasMaxLength(2000);
        builder.Property(x => x.Status).IsEnumText();
        builder.Property(x => x.PreferredTimeOfDay).IsEnumText();
        builder.Property(x => x.BudgetMin).HasPrecision(18, 2);
        builder.Property(x => x.BudgetMax).HasPrecision(18, 2);
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasOne<User>().WithMany().HasForeignKey(x => x.CustomerUserId);
        builder.HasOne<Service>().WithMany().HasForeignKey(x => x.ServiceId);
        builder.HasOne<ServiceCategory>().WithMany().HasForeignKey(x => x.CategoryId);
        builder.HasOne<Address>().WithMany().HasForeignKey(x => x.AddressId);
        builder.HasOne<Ward>().WithMany().HasForeignKey(x => x.WardId);
        builder.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookedBookingId);

        builder.HasIndex(x => new { x.Status, x.ExpiresAt }).HasDatabaseName("IX_JobRequests_Status_ExpiresAt");
        builder.HasIndex(x => new { x.CustomerUserId, x.CreatedAt })
            .IsDescending(false, true)
            .HasDatabaseName("IX_JobRequests_CustomerUserId_CreatedAt");
    }
}
