using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Payments;

namespace WorkerMarketplace.Core.Trust;

/// <summary>How a dispute ended (one per case); its outcomes can be combined (UX-22).</summary>
public sealed class DisputeResolution : AuditedEntity
{
    public long Id { get; set; }
    public long CaseId { get; set; }
    public long ResolvedByUserId { get; set; }
    public DateTime ResolvedAt { get; set; }
    public string ReasonNote { get; set; } = "";
    public DisputeFinalStatus FinalBookingStatus { get; set; }
    public long? FollowUpBookingId { get; set; }
}

public enum DisputeFinalStatus
{
    Completed,
    Refunded,
    Cancelled,
}

/// <summary>One outcome of a dispute resolution.</summary>
public sealed class DisputeOutcome : AuditedEntity
{
    public long Id { get; set; }
    public long ResolutionId { get; set; }
    public DisputeOutcomeType Outcome { get; set; }
    public FaultParty? FaultParty { get; set; }
    public decimal? Amount { get; set; }
    public long? RefundId { get; set; }
}

public enum DisputeOutcomeType
{
    NoAction,
    PriceReduction,
    PartialRefund,
    FullRefund,
    Rework,
    ProviderPenalty,
    CustomerPenalty,
}
