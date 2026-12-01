using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Operations;

/// <summary>
/// ops.AuditLogs — one permanent trail of sensitive actions (SCHEMA_TABLES §11). Append-only: rows can never be
/// changed or deleted. Never put passwords, codes, tokens or document contents in the JSON columns.
/// </summary>
public sealed class AuditLog : CreationAuditedEntity
{
    public long Id { get; set; }
    public DateTime OccurredAtUtc { get; set; }
    public long? ActorUserId { get; set; }
    public string ActorRole { get; set; } = "";

    /// <summary>What happened, e.g. <c>auth.staff-login</c>, <c>kyc.approve</c>.</summary>
    public string Action { get; set; } = "";
    public string EntityType { get; set; } = "";
    public string EntityId { get; set; } = "";
    public string? BeforeJson { get; set; }
    public string? AfterJson { get; set; }

    /// <summary>Link to ops.ReasonCodes; the foreign key is added when that table is created (D-042).</summary>
    public short? ReasonCodeId { get; set; }
    public string? Note { get; set; }
    public string? IpAddress { get; set; }
    public string? CorrelationId { get; set; }
}
