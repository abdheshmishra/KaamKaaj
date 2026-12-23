using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Trust;

/// <summary>
/// One restriction or suspension of an account, with its reason (FR-AUTH-012). <c>Users.Status</c> holds the current
/// value; these rows are the history. A restriction ends when it is lifted.
/// </summary>
public sealed class AccountRestriction : AuditedEntity
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public long UserId { get; set; }
    public RestrictionLevel Level { get; set; }
    public int ReasonCodeId { get; set; }
    public string Note { get; set; } = "";
    public DateTime StartsAt { get; set; }

    /// <summary>Planned end (shown to staff); the account stays restricted until someone lifts it.</summary>
    public DateTime? EndsAt { get; set; }

    public DateTime? LiftedAt { get; set; }
    public long? LiftedByUserId { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
