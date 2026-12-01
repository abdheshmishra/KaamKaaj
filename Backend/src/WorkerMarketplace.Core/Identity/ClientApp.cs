namespace WorkerMarketplace.Core.Identity;

/// <summary>Which app a session or device belongs to.</summary>
public enum ClientApp
{
    CustomerApp,
    ProviderApp,
    CustomerWeb,
    ProviderWeb,
    AdminWeb,
}
