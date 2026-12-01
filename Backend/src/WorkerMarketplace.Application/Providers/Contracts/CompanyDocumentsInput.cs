namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>The company documents step.</summary>
public sealed record CompanyDocumentsInput(Guid? RegistrationCertificateUploadId, Guid? PanVatCertificateUploadId,
    Guid? AuthorityLetterUploadId, bool? ConsentGiven);
