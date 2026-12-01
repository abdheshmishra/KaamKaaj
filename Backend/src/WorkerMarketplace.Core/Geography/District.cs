using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Geography;

/// <summary>geo.Districts</summary>
public sealed class District : AuditedEntity
{
    public short Id { get; set; }
    public short ProvinceId { get; set; }
    public string NameEn { get; set; } = "";
    public string NameNe { get; set; } = "";
}
