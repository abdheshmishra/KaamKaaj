using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Operations;

/// <summary>A first-party usage event (UX-40) with no personal data; kept for a short time (OD-09).</summary>
public sealed class ProductEvent : CreationAuditedEntity
{
    public long Id { get; set; }
    public string EventType { get; set; } = "";
    public long? UserId { get; set; }
    public Guid? AnonymousId { get; set; }
    public Guid? SessionPublicId { get; set; }
    public DateTime OccurredAt { get; set; }
    public string? PropsJson { get; set; }
}

/// <summary>The product events the apps may send.</summary>
public static class ProductEventTypes
{
    public static readonly IReadOnlyList<string> All =
    [
        "search", "provider-viewed", "booking-started", "booking-submitted", "quote-request-started",
        "quote-request-submitted",
    ];
}
