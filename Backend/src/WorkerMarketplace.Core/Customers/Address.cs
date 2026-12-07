using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Customers;

/// <summary>
/// cus.Addresses — a customer's saved address. Bookings copy the address text when they are made, so editing or
/// deleting an address never changes an existing booking.
/// </summary>
public sealed class Address : AuditedEntity
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public long UserId { get; set; }

    /// <summary>The customer's own name for it, e.g. "Home".</summary>
    public string Label { get; set; } = "";
    public int WardId { get; set; }
    public string StreetLandmark { get; set; } = "";

    /// <summary>Optional map pin; both set or both empty. Never used to match providers.</summary>
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public bool IsDefault { get; set; }

    /// <summary>True once the customer deletes it; the row is kept as history.</summary>
    public bool IsDeleted { get; set; }

    public byte[] RowVersion { get; set; } = [];
}
