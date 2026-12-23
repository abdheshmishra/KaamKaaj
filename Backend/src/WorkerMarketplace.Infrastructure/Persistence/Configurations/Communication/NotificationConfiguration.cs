using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Communication;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Communication;

internal sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("Notifications", CommunicationTables.Schema,
            t => t.HasEnumCheck<NotificationSide>(nameof(Notification.Side)));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PublicId).ValueGeneratedNever();
        builder.HasIndex(x => x.PublicId).IsUnique().HasDatabaseName("UX_Notifications_PublicId");
        builder.Property(x => x.Side).IsEnumText();
        builder.Property(x => x.Type).IsCode(50);
        builder.Property(x => x.Title).HasMaxLength(150);
        builder.Property(x => x.Body).HasMaxLength(500);
        builder.Property(x => x.DeepLink).IsCode(300);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        builder.HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId);
        builder.HasOne<SupportCase>().WithMany().HasForeignKey(x => x.CaseId);
        builder.HasOne<OutboxMessage>().WithMany().HasForeignKey(x => x.OutboxMessageId);

        // One entry per event and person, so a retried event can't add a second one (FR-NOT-003).
        builder.HasIndex(x => new { x.OutboxMessageId, x.UserId }).IsUnique()
            .HasFilter("[OutboxMessageId] IS NOT NULL")
            .HasDatabaseName("UX_Notifications_OutboxMessageId_UserId");
        builder.HasIndex(x => new { x.UserId, x.ReadAt, x.Id }).IsDescending(false, false, true)
            .HasDatabaseName("IX_Notifications_UserId_ReadAt_Id");
        builder.HasIndex(x => x.DeliveredAt).HasFilter("[DeliveredAt] IS NULL")
            .HasDatabaseName("IX_Notifications_NotDelivered");
    }
}
