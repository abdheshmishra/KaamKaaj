namespace WorkerMarketplace.Application.Catalog.Contracts;

/// <summary>Body for reordering the services of one category: each of its services, once, in the new order.</summary>
public sealed record ServiceReorderRequest(Guid? CategoryId, IReadOnlyList<Guid>? OrderedIds);
