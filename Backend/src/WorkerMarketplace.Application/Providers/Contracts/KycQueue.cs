using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>One page of the verification queue.</summary>
public sealed record KycQueue(IReadOnlyList<KycQueueItem> Items, int Page, int PageSize, int TotalCount);

public sealed record KycQueueItem(Guid ApplicationPublicId, ApplicationType Type, bool IsCompanyAdminIdCheck,
    string? ApplicantName, string? CompanyName, string? PhoneMasked, ApplicationStatus Status, DateTime? SubmittedAtUtc,
    bool Rereview, bool? Bookable, string? ReviewerName, int DocumentCount);
