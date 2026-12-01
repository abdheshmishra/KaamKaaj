using System.Text.Json.Serialization;
using WorkerMarketplace.Application.Files.Contracts;
using WorkerMarketplace.Application.Providers.Contracts;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Companies.Contracts;

/// <summary>The company's details as its admin sees them.</summary>
public sealed record CompanyProfileView(
    Guid CompanyId,
    ProviderStatus Status,
    string LegalName,
    string TradeName,
    string RegistrationNo,
    string PanVatNo,
    string OfficeAddressText,
    OfficeWardView? OfficeWard,
    string ContactPhone,
    string? Email,
    RepresentativeView Representative,
    FileLink? Logo,
    IReadOnlyList<BadgeItem> Badges,
    Guid OwnerUserId,
    OpenApplicationRef? OpenReReview)
{
    /// <summary>Sent as the ETag header, not in the body.</summary>
    [JsonIgnore]
    public string Etag { get; init; } = "";
}

public sealed record OfficeWardView(int WardId, int WardNo, NamedRef Municipality, NamedRef District, bool IsEnabled);

public sealed record NamedRef(int Id, string Name);

public sealed record RepresentativeView(Guid UserId, string? FullName, string Title);
