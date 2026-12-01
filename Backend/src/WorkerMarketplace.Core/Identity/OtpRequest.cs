using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Identity;

/// <summary>idn.OtpRequests — one row per code sent. Only a keyed hash of the code is stored.</summary>
public sealed class OtpRequest : CreationAuditedEntity
{
    public long Id { get; set; }
    public string PhoneNumber { get; set; } = "";
    public long? UserId { get; set; }
    public OtpPurpose Purpose { get; set; }
    public byte[] CodeHash { get; set; } = [];
    public DateTime ExpiresAt { get; set; }
    public byte AttemptCount { get; set; }
    public byte MaxAttempts { get; set; } = 5;
    public DateTime? ConsumedAt { get; set; }
    public DateTime? InvalidatedAt { get; set; }
    public string? RequestIp { get; set; }
    public string? DeviceId { get; set; }
}
