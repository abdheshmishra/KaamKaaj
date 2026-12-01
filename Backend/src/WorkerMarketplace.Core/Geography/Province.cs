using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Geography;

/// <summary>geo.Provinces</summary>
public sealed class Province : AuditedEntity
{
    public short Id { get; set; }
    public string NameEn { get; set; } = "";
    public string NameNe { get; set; } = "";
}
