using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Catalog;

// Catalog and pricing (SCHEMA_TABLES §4, schema "cat"). Admins change these without a code release (FR-CAT-001).
// Categories and services keep a full change history (temporal tables), so "what was the price on date X" is answerable.

/// <summary>How a service can be booked.</summary>
public enum BookingMode
{
    FixedPrice,
    Quotation,
    Both,
}

/// <summary>How a fixed price is counted (required unless the service is quotation-only).</summary>
public enum PriceBasis
{
    Fixed,
    PerUnit,
    PerHour,
    StartingFrom,
}

/// <summary>cat.ServiceCategories — e.g. Plumbing.</summary>
public sealed class ServiceCategory : AuditedEntity
{
    public int Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public string NameEn { get; set; } = "";
    public string? NameNe { get; set; }
    public string? DescriptionEn { get; set; }
    public string? DescriptionNe { get; set; }
    public long? IconFileId { get; set; }
    public int SortOrder { get; set; }

    /// <summary>Only active categories appear to customers. Activation needs a Nepali name (UX-38).</summary>
    public bool IsActive { get; set; }

    public byte[] RowVersion { get; set; } = [];
}

/// <summary>cat.Services — e.g. Tap repair, in a category.</summary>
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

    /// <summary>Provider rates must be inside this range (D-011). Set by pricing staff only.</summary>
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public decimal? VisitFee { get; set; }
    public decimal? InspectionFee { get; set; }
    public string? FeeDisclosureEn { get; set; }
    public string? FeeDisclosureNe { get; set; }
    public string? WhatsIncludedEn { get; set; }
    public string? WhatsIncludedNe { get; set; }

    /// <summary>Slot length in minutes (FR-BKF-014).</summary>
    public short DefaultDurationMinutes { get; set; } = 120;

    /// <summary>Largest quantity bookable at a fixed price; larger jobs use "Get quotes" (FR-BKF-015).</summary>
    public short MaxQuantity { get; set; } = 20;

    public int SortOrder { get; set; }
    public bool IsActive { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>
/// cat.CommissionRules — the platform's percentage per category (D-014). A change is a new row; the old row only gets
/// its end time. Bookings keep a copy of the percentage, so changes never affect existing bookings (FR-CAT-006).
/// </summary>
public sealed class CommissionRule : CreationAuditedEntity
{
    public int Id { get; set; }
    public int CategoryId { get; set; }
    public decimal CommissionPercent { get; set; }
    public DateTime EffectiveFromUtc { get; set; }
    public DateTime? EffectiveToUtc { get; set; }
}
