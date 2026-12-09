using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Quotes;

/// <summary>
/// bkg.InspectionOffers — instead of a price, a provider offers to come and look first, for the service's inspection
/// fee, at a time they propose.
/// </summary>
public sealed class InspectionOffer : AuditedEntity
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public long JobRequestId { get; set; }
    public long ProviderId { get; set; }
    public decimal Fee { get; set; }
    public string TermsText { get; set; } = "";
    public DateTime ValidUntil { get; set; }
    public DateTime ProposedSlotStart { get; set; }
    public DateTime ProposedSlotEnd { get; set; }
    public InspectionOfferStatus Status { get; set; } = InspectionOfferStatus.Offered;
    public byte[] RowVersion { get; set; } = [];
}
