using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Providers;

/// <summary>prv.KycDocuments — identity and business documents of one round. Files are Restricted.</summary>
public sealed class KycDocument : AuditedEntity
{
    public long Id { get; set; }
    public long ApplicationId { get; set; }
    public long OwnerUserId { get; set; }
    public KycDocumentType DocumentType { get; set; }
    public long FileId { get; set; }
    public KycReviewStatus ReviewStatus { get; set; } = KycReviewStatus.Pending;
    public string? DocumentNumber { get; set; }
    public short? IssueDistrictId { get; set; }

    /// <summary>False once replaced by a newer upload in the same step; the row is kept as history.</summary>
    public bool IsActive { get; set; } = true;
}
