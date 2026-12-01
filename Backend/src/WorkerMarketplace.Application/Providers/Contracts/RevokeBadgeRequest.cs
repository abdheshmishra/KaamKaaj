using WorkerMarketplace.Application.Common;

namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>Removes a provider's label, with a reason.</summary>
public sealed record RevokeBadgeRequest(ReasonBlock? Reason);
