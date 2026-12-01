namespace WorkerMarketplace.Application.Catalog.Contracts;

/// <summary>Body for reordering categories: every category, once, in the new order.</summary>
public sealed record ReorderRequest(IReadOnlyList<Guid>? OrderedIds);
