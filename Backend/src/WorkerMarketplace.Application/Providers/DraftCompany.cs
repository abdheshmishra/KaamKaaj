namespace WorkerMarketplace.Application.Providers;

/// <summary>Company details as entered in an application (stored in DraftJson; do not rename the properties).</summary>
internal sealed record DraftCompany(string LegalName, string TradeName, string RegistrationNo, string PanVatNo,
    string OfficeAddressText, int? OfficeWardId, string ContactPhone, string? Email, string RepresentativeTitle,
    long? LogoFileId);
