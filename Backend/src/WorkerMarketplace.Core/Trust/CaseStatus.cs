namespace WorkerMarketplace.Core.Trust;

/// <summary>Where a support case is. Open, UnderReview and AwaitingInformation count as open.</summary>
public enum CaseStatus
{
    Open,
    UnderReview,
    AwaitingInformation,
    Resolved,
    Rejected,
}
