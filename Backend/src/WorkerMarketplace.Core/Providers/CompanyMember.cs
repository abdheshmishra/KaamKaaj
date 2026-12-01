using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Providers;

/// <summary>prv.CompanyMembers — a person working for a company. One active company per person.</summary>
public sealed class CompanyMember : AuditedEntity
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public long CompanyProviderId { get; set; }
    public long UserId { get; set; }
    public MemberRole MemberRole { get; set; }
    public MemberStatus Status { get; set; } = MemberStatus.Active;
    public DateTime JoinedAt { get; set; }
    public DateTime? DeactivatedAt { get; set; }
    public long? DeactivatedByUserId { get; set; }
    public bool IsOnDuty { get; set; }

    /// <summary>Company admins become assignable only after their own ID is verified.</summary>
    public bool CanBeAssigned { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
