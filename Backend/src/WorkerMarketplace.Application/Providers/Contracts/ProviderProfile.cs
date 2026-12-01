using System.Text.Json.Serialization;
using WorkerMarketplace.Application.Files.Contracts;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>An approved provider's profile, labels and whether customers can book them now.</summary>
public sealed record ProviderProfile(Guid ProviderId, ProviderType Type, string DisplayName, ProviderStatus Status,
    FileLink? Photo, string? BioEn, string? BioNe, DateOnly? MemberSince, decimal? RatingAverage, int RatingCount,
    int CompletedJobCount, IReadOnlyList<BadgeItem> Badges, bool? IsOnDuty, Bookability Bookability,
    OpenApplicationRef? OpenApplication)
{
    /// <summary>Sent as the ETag header, not in the body.</summary>
    [JsonIgnore]
    public string Etag { get; init; } = "";
}

public sealed record BadgeItem(Guid BadgeId, BadgeType Badge, string? Category);

/// <summary>Whether customers can book the provider now, and the reasons if not.</summary>
public sealed record Bookability(bool IsBookable, IReadOnlyList<string> Reasons, int OutOfRangeServiceCount);

public sealed record OpenApplicationRef(Guid ApplicationId, ApplicationType Type, ApplicationStatus Status);
