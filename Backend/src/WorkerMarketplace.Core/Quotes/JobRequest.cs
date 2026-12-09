using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Quotes;

/// <summary>
/// bkg.JobRequests — a customer asking up to five providers for a price. It ends when the customer books one of the
/// answers, cancels it, or it expires.
/// </summary>
public sealed class JobRequest : AuditedEntity
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public long CustomerUserId { get; set; }
    public int ServiceId { get; set; }
    public int CategoryId { get; set; }
    public string Description { get; set; } = "";
    public long AddressId { get; set; }

    /// <summary>Copied from the address, for matching providers.</summary>
    public int WardId { get; set; }
    public DateTime? PreferredFrom { get; set; }
    public DateTime? PreferredTo { get; set; }
    public PreferredTimeOfDay PreferredTimeOfDay { get; set; } = PreferredTimeOfDay.Any;
    public decimal? BudgetMin { get; set; }
    public decimal? BudgetMax { get; set; }
    public JobRequestStatus Status { get; set; } = JobRequestStatus.Open;
    public DateTime ExpiresAt { get; set; }

    /// <summary>The booking made from it, while that booking keeps it closed.</summary>
    public long? BookedBookingId { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
