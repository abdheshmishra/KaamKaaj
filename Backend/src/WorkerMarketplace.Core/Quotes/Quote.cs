using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Quotes;

/// <summary>
/// bkg.Quotes — one provider's price "thread" for one request or booking. Every change is a new version; versions are
/// never edited.
/// </summary>
public sealed class Quote : AuditedEntity
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public long? JobRequestId { get; set; }
    public long? BookingId { get; set; }
    public long ProviderId { get; set; }
    public QuotePurpose Purpose { get; set; }
    public int CurrentVersionNo { get; set; }
}
