using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Providers;

/// <summary>
/// prv.CompanyInvitations — a company admin's invitation for a phone number to join the company.
/// Only a hash of the link's token is stored; the token itself is sent by SMS and never kept.
/// </summary>
public sealed class CompanyInvitation : AuditedEntity
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public long CompanyProviderId { get; set; }
    public string PhoneNumber { get; set; } = "";

    /// <summary>A label for the admin's own list (for example "Ram (cleaner)"); never shown to the invitee.</summary>
    public string? DisplayName { get; set; }
    public byte[] TokenHash { get; set; } = [];
    public DateTime ExpiresAt { get; set; }
    public InvitationStatus Status { get; set; } = InvitationStatus.Pending;
    public long? AcceptedByUserId { get; set; }
    public DateTime? AcceptedAt { get; set; }
}
