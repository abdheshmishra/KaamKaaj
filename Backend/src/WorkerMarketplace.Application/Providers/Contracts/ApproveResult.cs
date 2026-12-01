using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>The approved application and the labels granted by the approval.</summary>
public sealed record ApproveResult(Guid ApplicationPublicId, ApplicationStatus Status,
    IReadOnlyList<string> BadgesGranted);
