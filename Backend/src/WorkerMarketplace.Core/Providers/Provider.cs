using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Providers;

/// <summary>
/// prv.Providers — the bookable party: one individual worker or one company. Not shown to customers until an
/// admin approves the identity check.
/// </summary>
public sealed class Provider : AuditedEntity
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public ProviderType Type { get; set; }
    public long OwnerUserId { get; set; }

    /// <summary>"Hari T." (first name + last initial) or the company's trade name.</summary>
    public string DisplayName { get; set; } = "";
    public ProviderStatus Status { get; set; } = ProviderStatus.Draft;
    public bool IsOnDuty { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public DateTime? ReapplyAllowedAfter { get; set; }
    public decimal? RatingAverage { get; set; }
    public int RatingCount { get; set; }
    public int CompletedJobCount { get; set; }
    public long? ProfilePhotoFileId { get; set; }
    public string? BioEn { get; set; }
    public string? BioNe { get; set; }
    public DateOnly? MemberSince { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
