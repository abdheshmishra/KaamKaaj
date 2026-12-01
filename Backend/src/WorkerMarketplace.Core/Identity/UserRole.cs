using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Identity;

/// <summary>idn.UserRoles — a user can hold several roles; the active one is chosen per session.</summary>
public sealed class UserRole : AuditedEntity
{
    public long UserId { get; set; }
    public RoleId RoleId { get; set; }
    public DateTime GrantedAt { get; set; }
    public DateTime? RevokedAt { get; set; }
}
