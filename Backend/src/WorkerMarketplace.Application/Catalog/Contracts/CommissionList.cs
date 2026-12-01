namespace WorkerMarketplace.Application.Catalog.Contracts;

/// <summary>The current commission of every category.</summary>
public sealed record CommissionList(IReadOnlyList<CommissionItem> Items);

/// <summary>The current commission of one category (empty when none has been set yet).</summary>
public sealed record CommissionItem(
    Guid CategoryPublicId,
    string Category,
    decimal? CommissionPercent,
    DateTime? EffectiveFromUtc,
    string? ChangedBy,
    string? Etag);
