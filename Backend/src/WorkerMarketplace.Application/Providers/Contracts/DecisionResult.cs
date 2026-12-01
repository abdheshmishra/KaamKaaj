using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>The new status, and when a rejected applicant may apply again.</summary>
public sealed record DecisionResult(ApplicationStatus Status, DateTime? ReapplyAllowedAfterUtc);
