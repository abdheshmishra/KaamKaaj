using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Discovery.Contracts;

/// <summary>A customer's provider search, already read from the query string.</summary>
public sealed record ProviderSearchQuery(
    Guid ServiceId,
    int WardId,
    DateTime SlotStartUtc,
    DateTime SlotEndUtc,
    int? Quantity,
    ProviderType? Type,
    int? MinRating,
    decimal? MinPrice,
    decimal? MaxPrice,
    IReadOnlyList<BadgeType> Badges,
    SearchSort Sort,
    int Limit,
    string? Cursor);

public enum SearchSort
{
    Recommended,
    Rating,
    Price,
}
