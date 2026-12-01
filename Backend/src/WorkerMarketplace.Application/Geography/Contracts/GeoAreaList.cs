using System.Text.Json.Serialization;
using WorkerMarketplace.Core.Geography;

namespace WorkerMarketplace.Application.Geography.Contracts;

/// <summary>One level of the area picker: provinces, or the children of one district, municipality…</summary>
public sealed record GeoAreaList(GeoLevel Level, int? ParentId, IReadOnlyList<GeoAreaItem> Items);

/// <summary>
/// One area. Wards add their number and whether they are open for service; municipalities add their type; upper
/// levels say whether they contain any open ward.
/// </summary>
public sealed record GeoAreaItem(int Id, string Name, string NameEn)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? WardNo { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? IsEnabled { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public MunicipalityType? Type { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? HasEnabledWards { get; init; }
}

public enum GeoLevel
{
    Province,
    District,
    Municipality,
    Ward,
}
