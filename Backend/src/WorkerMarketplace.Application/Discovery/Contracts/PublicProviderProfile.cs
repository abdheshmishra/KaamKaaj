using System.Text.Json.Serialization;
using WorkerMarketplace.Application.Files.Contracts;
using WorkerMarketplace.Application.Providers.Contracts;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Discovery.Contracts;

/// <summary>
/// What customers see about a provider. Never: phone, legal name, date of birth, documents, address, registration or
/// PAN numbers, complaints or internal flags. <c>IsListed</c> and <c>Bookability</c> are filled only in the provider's
/// own preview.
/// </summary>
public sealed record PublicProviderProfile(
    Guid ProviderId,
    ProviderType Type,
    string DisplayName,
    FileLink? Photo,
    string? Bio,
    DateOnly? MemberSince,
    bool IsBookable,
    IReadOnlyList<PublicBadge> Badges,
    decimal? RatingAverage,
    int RatingCount,
    bool IsNew,
    int CompletedJobCount,
    IReadOnlyList<PublicService> Services,
    IReadOnlyList<PublicArea> Areas)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? IsListed { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Bookability? Bookability { get; init; }
}

public sealed record PublicBadge(Guid BadgeId, BadgeType Badge, Guid? CategoryId, string? CategoryName);

public sealed record PublicService(
    Guid ServiceId,
    string Name,
    string CategoryName,
    BookingMode BookingMode,
    PriceBasis? PriceBasis,
    decimal? Rate,
    string? UnitName,
    decimal? MinHours);

public sealed record PublicArea(int MunicipalityId, string MunicipalityName, IReadOnlyList<int> WardNos);
