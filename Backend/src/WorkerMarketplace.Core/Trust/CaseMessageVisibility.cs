namespace WorkerMarketplace.Core.Trust;

/// <summary>Who can read a case message: both sides of the case, or only the support team.</summary>
public enum CaseMessageVisibility
{
    Parties,
    Internal,
}
