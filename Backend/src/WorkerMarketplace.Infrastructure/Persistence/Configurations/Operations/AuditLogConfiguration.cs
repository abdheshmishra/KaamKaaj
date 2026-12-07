using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Operations;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Operations;

internal sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs", OperationsTables.Schema, t =>
        {
            t.HasTrigger(AppendOnlyTables.Get(OperationsTables.Schema, "AuditLogs").TriggerName);
            t.HasCheck(nameof(AuditLog.BeforeJson), "[BeforeJson] IS NULL OR ISJSON([BeforeJson]) = 1");
            t.HasCheck(nameof(AuditLog.AfterJson), "[AfterJson] IS NULL OR ISJSON([AfterJson]) = 1");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ActorRole).IsCode(30);
        builder.Property(x => x.Action).IsCode(100);
        builder.Property(x => x.EntityType).IsCode(50);
        builder.Property(x => x.EntityId).IsCode(50);
        builder.Property(x => x.Note).HasMaxLength(1000);
        builder.Property(x => x.IpAddress).IsCode(45);
        builder.Property(x => x.CorrelationId).IsCode(64);
        builder.HasOne<ReasonCode>().WithMany().HasForeignKey(x => x.ReasonCodeId);
        builder.HasIndex(x => new { x.EntityType, x.EntityId, x.OccurredAt })
            .HasDatabaseName("IX_AuditLogs_EntityType_EntityId_OccurredAt");
        builder.HasIndex(x => new { x.ActorUserId, x.OccurredAt })
            .HasDatabaseName("IX_AuditLogs_ActorUserId_OccurredAt");
        builder.HasIndex(x => new { x.Action, x.OccurredAt })
            .HasDatabaseName("IX_AuditLogs_Action_OccurredAt");
    }
}
