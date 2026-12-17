using System.Text.Json.Serialization;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>
/// An application as its applicant sees it: status, step states, the values entered and earlier rounds.
/// </summary>
public sealed record ApplicationView(Guid ApplicationId, ApplicationType Type, ApplicationStatus Status,
    string? CurrentStep, Guid? ProviderId, Guid? CompanyId, Guid? PreviousApplicationId,
    IReadOnlyList<StepState> Steps, DateTime? SubmittedAtUtc, ApplicationDecision? Decision,
    DateTime? ReapplyAllowedFromUtc, ApplicationData Data, bool IsReReview, IReadOnlyList<ApplicationHistoryItem> History)
{
    /// <summary>The provider agreement version to accept when submitting (D-079).</summary>
    public string ProviderAgreementVersion { get; init; } = "";

    /// <summary>Sent as the ETag header, not in the body.</summary>
    [JsonIgnore]
    public string Etag { get; init; } = "";
}

/// <summary>One sign-up step and whether it is Complete, Missing or ChangesRequested.</summary>
public sealed record StepState(string Step, string State);

/// <summary>The staff decision on this round. The reviewer is never named to the applicant.</summary>
public sealed record ApplicationDecision(ApplicationStatus Status, object? Reason, string? Note, DateTime? ReviewedAtUtc);

/// <summary>An earlier round of the same application.</summary>
public sealed record ApplicationHistoryItem(Guid ApplicationId, ApplicationStatus Status, DateTime? SubmittedAtUtc,
    DateTime? ReviewedAtUtc, string? Reason);
