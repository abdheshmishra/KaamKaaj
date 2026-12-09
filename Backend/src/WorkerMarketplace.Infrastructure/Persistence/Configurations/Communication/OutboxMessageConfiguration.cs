using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Communication;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Communication;

internal sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("OutboxMessages", CommunicationTables.Schema, t =>
        {
            t.HasCheck(nameof(OutboxMessage.PayloadJson), "ISJSON([PayloadJson]) = 1");
            t.HasEnumCheck<OutboxChannel>(nameof(OutboxMessage.Channel), nullable: true);
            t.HasEnumCheck<OutboxStatus>(nameof(OutboxMessage.Status));
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.MessageType).IsCode(100);
        builder.Property(x => x.Channel).IsEnumText();
        builder.Property(x => x.Status).IsEnumText();
        builder.Property(x => x.IdempotencyKey).IsCode(100);
        builder.Property(x => x.LastError).HasMaxLength(1000);
        builder.HasIndex(x => x.IdempotencyKey).IsUnique().HasDatabaseName("UX_OutboxMessages_IdempotencyKey");
        builder.HasIndex(x => new { x.Status, x.NextAttemptAt })
            .HasDatabaseName("IX_OutboxMessages_Status_NextAttemptAt");
    }
}
