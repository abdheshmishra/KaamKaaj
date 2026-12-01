namespace WorkerMarketplace.Application.Catalog.Contracts;

/// <summary>Answer to a commission change: the new rule and the percentage it replaced.</summary>
public sealed record CommissionChangeResult(
    Guid CategoryPublicId,
    decimal CommissionPercent,
    DateTime EffectiveFromUtc,
    decimal? PreviousPercent);
