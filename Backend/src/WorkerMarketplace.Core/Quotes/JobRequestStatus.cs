namespace WorkerMarketplace.Core.Quotes;

/// <summary>Where a customer's request for quotes is.</summary>
public enum JobRequestStatus
{
    Open,
    QuotesReceived,
    Booked,
    Expired,
    Cancelled,
}
