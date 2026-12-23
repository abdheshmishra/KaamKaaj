using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Trust;

internal sealed class FraudFlagConfiguration : IEntityTypeConfiguration<FraudFlag>
{
    public void Configure(EntityTypeBuilder<FraudFlag> builder)
    {
        builder.ToTable("FraudFlags", TrustTables.Schema, t =>
        {
            t.HasEnumCheck<FraudFlagSource>(nameof(FraudFlag.Source));
            t.HasEnumCheck<FraudFlagSeverity>(nameof(FraudFlag.Severity));
            t.HasEnumCheck<FraudFlagStatus>(nameof(FraudFlag.Status));
            t.HasCheck("Subject", "[SubjectUserId] IS NOT NULL OR [ProviderId] IS NOT NULL OR [BookingId] IS NOT NULL");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PublicId).ValueGeneratedNever();
        builder.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_FraudFlags_PublicId");
        builder.Property(x => x.FlagType).IsCode(50);
        builder.Property(x => x.Source).IsEnumText();
        builder.Property(x => x.Severity).IsEnumText();
        builder.Property(x => x.Status).IsEnumText();
        builder.Property(x => x.Note).HasMaxLength(1000);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.SubjectUserId);
        builder.HasOne<Provider>().WithMany().HasForeignKey(x => x.ProviderId);
        builder.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.ResolvedByUserId);
        builder.HasIndex(x => new { x.Status, x.CreatedAt }).HasDatabaseName("IX_FraudFlags_Status_CreatedAt");
        builder.HasIndex(x => x.SubjectUserId).HasDatabaseName("IX_FraudFlags_SubjectUserId");
        builder.HasIndex(x => x.ProviderId).HasDatabaseName("IX_FraudFlags_ProviderId");
        builder.HasIndex(x => x.BookingId).HasDatabaseName("IX_FraudFlags_BookingId");
    }
}
