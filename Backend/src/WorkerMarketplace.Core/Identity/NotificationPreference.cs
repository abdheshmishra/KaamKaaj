using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Identity;

/// <summary>idn.NotificationPreferences — one row per user.</summary>
public sealed class NotificationPreference : AuditedEntity
{
    public long UserId { get; set; }
    public bool MarketingOptIn { get; set; }
}
