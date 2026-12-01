using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>The removed label.</summary>
public sealed record RevokeBadgeResult(Guid BadgePublicId, BadgeType Badge, DateTime RevokedAtUtc);
