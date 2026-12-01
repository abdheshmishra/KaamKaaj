using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Geography;

/// <summary>geo.Municipalities</summary>
public sealed class Municipality : AuditedEntity
{
    public int Id { get; set; }
    public short DistrictId { get; set; }
    public string NameEn { get; set; } = "";
    public string NameNe { get; set; } = "";
    public MunicipalityType Type { get; set; }
}
