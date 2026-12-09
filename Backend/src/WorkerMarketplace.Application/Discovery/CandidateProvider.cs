using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Discovery;

/// <summary>A provider who offers the service in the ward, with the facts shown in search results.</summary>
internal sealed record CandidateProvider(
    long Id,
    Guid PublicId,
    ProviderType Type,
    string DisplayName,
    long? PhotoFileId,
    decimal? RatingAverage,
    int RatingCount,
    int CompletedJobCount,
    DateOnly? MemberSince,
    decimal Rate);
