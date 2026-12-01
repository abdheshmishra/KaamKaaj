using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Providers;

/// <summary>prv.AvailabilityRules — weekly hours in Kathmandu local time.</summary>
public sealed class AvailabilityRule : AuditedEntity
{
    public long Id { get; set; }
    public long ProviderId { get; set; }

    /// <summary>Null = the provider's own hours; set = a company member's own hours.</summary>
    public long? MemberUserId { get; set; }

    /// <summary>0 = Sunday … 6 = Saturday.</summary>
    public byte DayOfWeek { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }

    /// <summary>False once replaced by newer weekly hours; the row is kept as history.</summary>
    public bool IsActive { get; set; } = true;
}
