using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>Free-text search of the verification queue. Sent in the body so the text never appears in URLs.</summary>
public sealed record KycSearchRequest(string? Q, KycSearchFilters? Filters, int? Page, int? PageSize);

public sealed record KycSearchFilters(IReadOnlyList<ApplicationType>? Type, IReadOnlyList<ApplicationStatus>? Status);
