namespace WorkerMarketplace.Core.Quotes;

/// <summary>bkg.JobRequestRecipients — a provider invited to answer a request, and how they answered.</summary>
public sealed class JobRequestRecipient
{
    public long JobRequestId { get; set; }
    public long ProviderId { get; set; }
    public DateTime NotifiedAt { get; set; }
    public RecipientResponse Response { get; set; } = RecipientResponse.Pending;
    public int? DeclineReasonCodeId { get; set; }
}
