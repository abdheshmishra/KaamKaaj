namespace WorkerMarketplace.Application.Companies.Contracts;

/// <summary>
/// The full set of company details. The legal name, registration number and PAN/VAT number must stay as approved;
/// changing them needs a new review.
/// </summary>
public sealed record CompanyProfileInput(
    string? LegalName,
    string? TradeName,
    string? RegistrationNo,
    string? PanVatNo,
    string? OfficeAddressText,
    int? OfficeWardId,
    string? ContactPhone,
    string? Email,
    string? RepresentativeTitle,
    Guid? LogoUploadId,
    bool? RemoveLogo);
