using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Identity;

/// <summary>idn.StaffPermissions — grant history; only the revoke columns may change.</summary>
public sealed class StaffPermission : CreationAuditedEntity
{
    public long Id { get; set; }
    public long UserId { get; set; }
    public short PermissionId { get; set; }
    public long GrantedByUserId { get; set; }
    public DateTime GrantedAt { get; set; }
    public long? RevokedByUserId { get; set; }
    public DateTime? RevokedAt { get; set; }
}
