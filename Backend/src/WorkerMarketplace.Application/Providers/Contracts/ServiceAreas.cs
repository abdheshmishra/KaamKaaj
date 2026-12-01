using System.Text.Json.Serialization;

namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>The wards a provider works in, grouped by municipality.</summary>
public sealed record ServiceAreas(IReadOnlyList<MunicipalityAreas> Items)
{
    /// <summary>Sent as the ETag header, not in the body.</summary>
    [JsonIgnore]
    public string Etag { get; init; } = "";
}

public sealed record MunicipalityAreas(int MunicipalityId, string MunicipalityName, IReadOnlyList<WardItem> Wards);

public sealed record WardItem(int WardId, byte WardNo, bool IsEnabled);
