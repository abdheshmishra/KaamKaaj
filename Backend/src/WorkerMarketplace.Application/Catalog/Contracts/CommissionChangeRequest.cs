using WorkerMarketplace.Application.Common;

namespace WorkerMarketplace.Application.Catalog.Contracts;

/// <summary>Body for setting a new commission for a category.</summary>
public sealed record CommissionChangeRequest(Guid? CategoryId, decimal? CommissionPercent, ReasonBlock? Reason);
