using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Customers;

/// <summary>
/// cus.CustomerProfiles — the customer side of a user. Name, email and language live on the user row.
/// </summary>
public sealed class CustomerProfile : AuditedEntity
{
    public long UserId { get; set; }
    public long? ProfilePhotoFileId { get; set; }
}
