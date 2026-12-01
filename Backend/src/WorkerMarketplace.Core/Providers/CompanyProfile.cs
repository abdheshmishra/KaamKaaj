using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Providers;

/// <summary>prv.CompanyProfiles — only for providers of type Company.</summary>
public sealed class CompanyProfile : AuditedEntity
{
    public long ProviderId { get; set; }
    public string LegalName { get; set; } = "";
    public string TradeName { get; set; } = "";
    public string RegistrationNo { get; set; } = "";
    public string PanVatNo { get; set; } = "";
    public string OfficeAddressText { get; set; } = "";
    public int? OfficeWardId { get; set; }

    /// <summary>Shown to customers on active company bookings.</summary>
    public string ContactPhone { get; set; } = "";
    public long RepresentativeUserId { get; set; }
    public string RepresentativeTitle { get; set; } = "";
    public string? Email { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
