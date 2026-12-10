using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Quotes;

/// <summary>
/// bkg.ExtraWorkFlags — a company member on the job tells the company admin that more work is needed. The admin
/// answers it by sending the customer an extra-work price.
/// </summary>
public sealed class ExtraWorkFlag : CreationAuditedEntity
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public long BookingId { get; set; }
    public long FlaggedByUserId { get; set; }
    public string Note { get; set; } = "";
    public long? ResolvedQuoteVersionId { get; set; }
    public DateTime? ResolvedAt { get; set; }
}
