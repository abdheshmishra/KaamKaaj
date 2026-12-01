using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

/// <summary>The sign-up steps, and which of them each kind of application has.</summary>
internal static class ApplicationSteps
{
    public const string Personal = "personal";
    public const string Documents = "documents";
    public const string Services = "services";
    public const string Rates = "rates";
    public const string Areas = "areas";
    public const string Availability = "availability";
    public const string Company = "company";
    public const string CompanyDocuments = "company-documents";

    public static string[] For(ApplicationType type) => type switch
    {
        ApplicationType.Individual => [Personal, Documents, Services, Rates, Areas, Availability],
        ApplicationType.Company => [Company, CompanyDocuments, Services, Rates, Areas, Availability],
        _ => [Personal, Documents],
    };
}
