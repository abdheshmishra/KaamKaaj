using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkerMarketplace.Core.Operations;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations;

// Table mappings for schema "ops" (SCHEMA_TABLES §11). Only the audit log exists so far (D-042).

internal static class Ops
{
    public const string Schema = "ops";
}

internal sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> b)
    {
        b.ToTable("AuditLogs", Ops.Schema, t =>
        {
            t.HasTrigger(AppendOnlyTables.Get(Ops.Schema, "AuditLogs").TriggerName);
            t.HasCheck(nameof(AuditLog.BeforeJson), "[BeforeJson] IS NULL OR ISJSON([BeforeJson]) = 1");
            t.HasCheck(nameof(AuditLog.AfterJson), "[AfterJson] IS NULL OR ISJSON([AfterJson]) = 1");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.ActorRole).IsCode(30);
        b.Property(x => x.Action).IsCode(100);
        b.Property(x => x.EntityType).IsCode(50);
        b.Property(x => x.EntityId).IsCode(50);
        b.Property(x => x.Note).HasMaxLength(1000);
        b.Property(x => x.IpAddress).IsCode(45);
        b.Property(x => x.CorrelationId).IsCode(64);
        b.HasIndex(x => new { x.EntityType, x.EntityId, x.OccurredAtUtc }).HasDatabaseName("IX_AuditLogs_EntityType_EntityId_OccurredAtUtc");
        b.HasIndex(x => new { x.ActorUserId, x.OccurredAtUtc }).HasDatabaseName("IX_AuditLogs_ActorUserId_OccurredAtUtc");
        b.HasIndex(x => new { x.Action, x.OccurredAtUtc }).HasDatabaseName("IX_AuditLogs_Action_OccurredAtUtc");
    }
}
