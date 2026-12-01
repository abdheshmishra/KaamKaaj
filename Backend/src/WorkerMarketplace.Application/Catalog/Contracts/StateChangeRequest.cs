using WorkerMarketplace.Application.Common;

namespace WorkerMarketplace.Application.Catalog;

/// <summary>Body for activating or deactivating a category or service.</summary>
public sealed record StateChangeRequest(ReasonBlock? Reason);
