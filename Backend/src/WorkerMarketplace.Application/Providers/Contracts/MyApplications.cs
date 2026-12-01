using WorkerMarketplace.Application.Companies.Contracts;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>The caller's latest application of each kind.</summary>
public sealed record MyApplications(IReadOnlyList<ApplicationSummary> Items, PendingInvitationRef? PendingInvitation);

public sealed record ApplicationSummary(Guid ApplicationId, ApplicationType Type, ApplicationStatus Status,
    string? CurrentStep, DateTime? SubmittedAtUtc, DateTime? ReapplyAllowedFromUtc);
