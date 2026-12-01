using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Geography;

// Location reference data (SCHEMA_TABLES §2, schema "geo"). The ward is the "area" used everywhere:
// addresses, provider service areas and matching. Data is seeded from a verified official list.

public enum MunicipalityType
{
    Metropolitan,
    SubMetropolitan,
    Municipality,
    RuralMunicipality,
}

/// <summary>geo.Provinces</summary>
public sealed class Province : AuditedEntity
{
    public short Id { get; set; }
    public string NameEn { get; set; } = "";
    public string NameNe { get; set; } = "";
}

/// <summary>geo.Districts</summary>
public sealed class District : AuditedEntity
{
    public short Id { get; set; }
    public short ProvinceId { get; set; }
    public string NameEn { get; set; } = "";
    public string NameNe { get; set; } = "";
}

/// <summary>geo.Municipalities</summary>
public sealed class Municipality : AuditedEntity
{
    public int Id { get; set; }
    public short DistrictId { get; set; }
    public string NameEn { get; set; } = "";
    public string NameNe { get; set; } = "";
    public MunicipalityType Type { get; set; }
}

/// <summary>geo.Wards — history of every change is kept by SQL Server (temporal table).</summary>
public sealed class Ward : AuditedEntity
{
    public int Id { get; set; }
    public int MunicipalityId { get; set; }
    public byte WardNo { get; set; }

    /// <summary>Admin switches pilot areas on/off (FR-GEO-003).</summary>
    public bool IsEnabled { get; set; }
}
