using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Trust;

/// <summary>
/// trs.Reviews — the customer's stars and comment for a completed booking. One per booking and customer, never
/// changed once written (a database trigger allows only hiding). Hidden reviews don't count towards the rating.
/// </summary>
public sealed class Review : CreationAuditedEntity
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public long BookingId { get; set; }
    public long ReviewerUserId { get; set; }
    public long ProviderId { get; set; }

    /// <summary>The company member who did the job; the review still counts for the company.</summary>
    public long? MemberUserId { get; set; }

    /// <summary>1 to 5 stars.</summary>
    public byte Rating { get; set; }
    public string? Comment { get; set; }
    public DateTime? HiddenAt { get; set; }
    public long? HiddenByUserId { get; set; }
    public int? HiddenReasonCodeId { get; set; }
}
