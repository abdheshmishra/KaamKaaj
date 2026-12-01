using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>Filters, paging and sort order for the verification queue.</summary>
public sealed record KycQueueQuery(IReadOnlyList<ApplicationType>? Types, IReadOnlyList<ApplicationStatus>? Statuses,
    DateOnly? From, DateOnly? To, bool? Rereview, bool? IdChanged, int Page, int PageSize, bool Descending);
