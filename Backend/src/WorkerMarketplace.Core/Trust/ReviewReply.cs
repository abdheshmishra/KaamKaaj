using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Trust;

/// <summary>
/// trs.ReviewReplies — the provider's one public answer to a review. Never changed once written (only hidden).
/// </summary>
public sealed class ReviewReply : CreationAuditedEntity
{
    public long Id { get; set; }
    public long ReviewId { get; set; }
    public long AuthorUserId { get; set; }
    public string Body { get; set; } = "";
    public DateTime? HiddenAt { get; set; }
    public long? HiddenByUserId { get; set; }
    public int? HiddenReasonCodeId { get; set; }
}
