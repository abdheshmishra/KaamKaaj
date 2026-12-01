using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

/// <summary>The groups of verification documents, and which ones an application still lacks.</summary>
internal static class RequiredDocuments
{
    /// <summary>Identity documents: citizenship or national ID (front and back) and a selfie.</summary>
    public static readonly KycDocumentType[] IdentityTypes =
    [
        KycDocumentType.CitizenshipFront, KycDocumentType.CitizenshipBack,
        KycDocumentType.NationalIdFront, KycDocumentType.NationalIdBack, KycDocumentType.Selfie,
    ];

    public static readonly KycDocumentType[] CompanyTypes =
        [KycDocumentType.CompanyRegistration, KycDocumentType.PanVatCertificate, KycDocumentType.AuthorityLetter];

    /// <summary>Optional proof of skill sent with the services step.</summary>
    public static readonly KycDocumentType[] EvidenceTypes =
        [KycDocumentType.SkillCertificate, KycDocumentType.PastWorkPhoto];

    /// <summary>
    /// Required document slots missing from this round. A person needs both sides of one ID (national ID if any
    /// national ID side was sent, otherwise citizenship) plus a selfie; a company needs all three company documents.
    /// </summary>
    public static List<string> MissingFor(ApplicationType type, IReadOnlyCollection<KycDocument> documents)
    {
        bool Has(KycDocumentType documentType) => documents.Any(d => d.DocumentType == documentType);

        if (type == ApplicationType.Company)
        {
            return CompanyTypes.Where(t => !Has(t)).Select(t => t.ToString()).ToList();
        }

        var usesNationalId = Has(KycDocumentType.NationalIdFront) || Has(KycDocumentType.NationalIdBack);
        KycDocumentType[] required = usesNationalId
            ? [KycDocumentType.NationalIdFront, KycDocumentType.NationalIdBack, KycDocumentType.Selfie]
            : [KycDocumentType.CitizenshipFront, KycDocumentType.CitizenshipBack, KycDocumentType.Selfie];
        return required.Where(t => !Has(t)).Select(t => t.ToString()).ToList();
    }
}
