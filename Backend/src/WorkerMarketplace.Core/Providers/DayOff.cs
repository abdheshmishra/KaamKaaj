using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Providers;

/// <summary>
/// prv.DaysOff — a worker's day off, or a company-wide closed day (a company row with no MemberUserId).
/// </summary>
public sealed class DayOff : AuditedEntity
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public long ProviderId { get; set; }

    /// <summary>
    /// Set for a company member's (or company admin's) own day off; null for individuals and company closed days.
    /// </summary>
    public long? MemberUserId { get; set; }
    public DateOnly OffDate { get; set; }
    public string? Note { get; set; }

    /// <summary>False once removed; the row is kept as history.</summary>
    public bool IsActive { get; set; } = true;
}
