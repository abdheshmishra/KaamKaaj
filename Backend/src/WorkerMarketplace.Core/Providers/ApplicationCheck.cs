using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Providers;

/// <summary>prv.ApplicationChecks — reviewer checklist results (append-only).</summary>
public sealed class ApplicationCheck : CreationAuditedEntity
{
    public long Id { get; set; }
    public long ApplicationId { get; set; }
    public string CheckCode { get; set; } = "";
    public bool Passed { get; set; }
    public long CheckedByUserId { get; set; }
    public DateTime CheckedAt { get; set; }
    public string? Note { get; set; }
}
