namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>The company details step.</summary>
public sealed record CompanyInput(string? LegalName, string? TradeName, string? RegistrationNo, string? PanVatNo,
    string? OfficeAddressText, int? OfficeWardId, string? ContactPhone, string? Email, string? RepresentativeTitle,
    Guid? LogoUploadId);
