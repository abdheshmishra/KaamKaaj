namespace WorkerMarketplace.Application.Catalog.Contracts;

/// <summary>Every commission a category has had, newest first.</summary>
public sealed record CommissionHistory(IReadOnlyList<CommissionVersion> Items);

/// <summary>One commission rule and the period it applied to.</summary>
public sealed record CommissionVersion(
    decimal CommissionPercent,
    DateTime EffectiveFromUtc,
    DateTime? EffectiveToUtc,
    string? CreatedBy);
