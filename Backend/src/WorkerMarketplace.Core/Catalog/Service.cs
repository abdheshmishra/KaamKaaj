using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Catalog;

/// <summary>
/// cat.Services — e.g. Tap repair, in a category. Admins change services without a code release, and every
/// change is kept in a history table so past prices can be looked up.
/// </summary>
public sealed class Service : AuditedEntity
{
    public int Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public int CategoryId { get; set; }
    public string NameEn { get; set; } = "";
    public string? NameNe { get; set; }
    public string? DescriptionEn { get; set; }
    public string? DescriptionNe { get; set; }
    public BookingMode BookingMode { get; set; }
    public PriceBasis? PriceBasis { get; set; }
    public string? UnitNameEn { get; set; }
    public string? UnitNameNe { get; set; }
    public decimal? MinHours { get; set; }

    /// <summary>Provider rates must be inside this range. Set by pricing staff only.</summary>
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public decimal? VisitFee { get; set; }
    public decimal? InspectionFee { get; set; }
    public string? FeeDisclosureEn { get; set; }
    public string? FeeDisclosureNe { get; set; }
    public string? WhatsIncludedEn { get; set; }
    public string? WhatsIncludedNe { get; set; }

    /// <summary>Slot length in minutes.</summary>
    public short DefaultDurationMinutes { get; set; } = 120;

    /// <summary>Largest quantity bookable at a fixed price; larger jobs use "Get quotes".</summary>
    public short MaxQuantity { get; set; } = 20;

    public int SortOrder { get; set; }
    public bool IsActive { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
