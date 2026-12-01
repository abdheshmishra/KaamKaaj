using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Identity;

/// <summary>idn.UserSessions — one signed-in device/app.</summary>
public sealed class UserSession : AuditedEntity
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public long UserId { get; set; }
    public RoleId ActiveRoleId { get; set; }
    public ClientApp App { get; set; }
    public string? DeviceName { get; set; }
    public string? Platform { get; set; }
    public DateTime LastSeenAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public string? RevokedReason { get; set; }
}
