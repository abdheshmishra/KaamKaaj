using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Providers;

/// <summary>prv.ProviderApplications — one row per KYC submission round.</summary>
public sealed class ProviderApplication : AuditedEntity
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public ApplicationType Type { get; set; }
    public long ApplicantUserId { get; set; }
    public long? ProviderId { get; set; }
    public long? CompanyProviderId { get; set; }
    public ApplicationStatus Status { get; set; } = ApplicationStatus.Draft;
    public string? CurrentStep { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public DateTime? ReviewStartedAt { get; set; }
    public long? ReviewedByUserId { get; set; }
    public DateTime? ReviewedAt { get; set; }

    /// <summary>Link to ops.ReasonCodes; the foreign key is added when that table is created.</summary>
    public int? DecisionReasonCodeId { get; set; }
    public string? DecisionNote { get; set; }
    public long? PreviousApplicationId { get; set; }

    /// <summary>
    /// Re-review rounds keep their changes here until approval; the live, verified data stays in use meanwhile.
    /// </summary>
    public string? DraftJson { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
