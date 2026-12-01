namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>The outcome of a skill check, and the label granted (if any).</summary>
public sealed record BadgeResult(Guid? BadgePublicId, string? Badge, string? Category, DateTime? GrantedAtUtc,
    bool BadgeGranted, bool CheckRecorded);
