namespace WorkerMarketplace.Core.Quotes;

/// <summary>How an invited provider answered a request for quotes. Each provider answers once.</summary>
public enum RecipientResponse
{
    Pending,
    Quoted,
    InspectionOffered,
    Declined,
}
