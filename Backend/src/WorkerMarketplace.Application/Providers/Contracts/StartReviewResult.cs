using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>The application now under review, and who is reviewing it.</summary>
public sealed record StartReviewResult(Guid ApplicationPublicId, ApplicationStatus Status, PersonRef Reviewer,
    IReadOnlyList<string> AllowedActions);
