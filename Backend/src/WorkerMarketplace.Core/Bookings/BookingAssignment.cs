using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Core.Bookings;

/// <summary>
/// bkg.BookingAssignments — who will do a job and when. The database refuses two current assignments for one booking,
/// two jobs starting at the same time for one individual worker, or for one company member.
/// An individual's job gets its row when accepted; a company job gets one when the admin picks a member.
/// </summary>
public sealed class BookingAssignment : AuditedEntity
{
    public long Id { get; set; }
    public long BookingId { get; set; }
    public long ProviderId { get; set; }

    /// <summary>Copied from the provider, so the database rules can tell individuals and companies apart.</summary>
    public ProviderType ProviderType { get; set; }

    /// <summary>The company member doing the job; empty for an individual worker.</summary>
    public long? MemberUserId { get; set; }

    /// <summary>Copied from the booking.</summary>
    public DateTime SlotStart { get; set; }
    public DateTime SlotEnd { get; set; }
    public long AssignedByUserId { get; set; }
    public DateTime AssignedAt { get; set; }

    /// <summary>False once ended (reassigned, cancelled or completed). Rows are kept, never deleted.</summary>
    public bool IsActive { get; set; } = true;
    public DateTime? EndedAt { get; set; }
    public AssignmentEndReason? EndReason { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
