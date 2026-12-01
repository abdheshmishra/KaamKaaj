using WorkerMarketplace.Application.Files.Contracts;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Discovery.Contracts;

/// <summary>One page of providers who can do the job at the chosen time. Never contains phone numbers or addresses.</summary>
public sealed record ProviderSearchResult(int TotalCount, string? NextCursor, IReadOnlyList<SearchItem> Items);

/// <summary>
/// One provider in the results. <c>RatingAverage</c> is null and <c>IsNew</c> true until the provider has enough
/// reviews for an average to mean something.
/// </summary>
public sealed record SearchItem(
    Guid ProviderId,
    ProviderType Type,
    string DisplayName,
    FileLink? Photo,
    IReadOnlyList<BadgeType> Badges,
    decimal? RatingAverage,
    int RatingCount,
    int CompletedJobCount,
    DateOnly? MemberSince,
    bool IsNew,
    PriceBasis? PriceBasis,
    decimal Rate,
    string? UnitName,
    decimal EstimatedTotal,
    bool FreeAtSlot,
    DateTime NextAvailableAtUtc);
