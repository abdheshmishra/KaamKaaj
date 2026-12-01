using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Identity;

/// <summary>idn.DeviceTokens — push notification addresses.</summary>
public sealed class DeviceToken : AuditedEntity
{
    public long Id { get; set; }
    public long UserId { get; set; }
    public long? SessionId { get; set; }
    public ClientApp App { get; set; }
    public string Platform { get; set; } = "";
    public string Token { get; set; } = "";
    public DateTime LastSeenAt { get; set; }
    public DateTime? DisabledAt { get; set; }
}
