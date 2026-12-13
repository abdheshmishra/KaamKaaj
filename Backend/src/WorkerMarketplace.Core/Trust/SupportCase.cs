using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Trust;

/// <summary>
/// trs.Cases — a complaint, dispute, support contact, completion follow-up or no-show report that the support team
/// handles. The description and photos are case messages; this row has none.
/// </summary>
public sealed class SupportCase : AuditedEntity
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();

    /// <summary><c>CS-1001</c>, <c>CS-1002</c>, ... from a database sequence.</summary>
    public string CaseNumber { get; set; } = "";
    public CaseType Type { get; set; }
    public int? CategoryReasonCodeId { get; set; }

    /// <summary>Empty only for a support contact, which is not about a booking.</summary>
    public long? BookingId { get; set; }

    /// <summary>Empty when the system opened the case.</summary>
    public long? RaisedByUserId { get; set; }

    /// <summary>One of <c>ActorRoles</c>.</summary>
    public string RaisedByRole { get; set; } = "";

    /// <summary>The other side of the booking, who can also see the case.</summary>
    public long? AgainstUserId { get; set; }
    public CaseStatus Status { get; set; } = CaseStatus.Open;
    public long? AssignedToUserId { get; set; }
    public long? AssignedByUserId { get; set; }
    public DateTime? AssignedAt { get; set; }
    public DateTime FirstResponseDueAt { get; set; }
    public DateTime ResolutionDueAt { get; set; }
    public DateTime? FirstRespondedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public DateTime? EscalatedAt { get; set; }
    public DateTime? InfoRequestDueAt { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
