namespace WorkerMarketplace.Application.Providers;

/// <summary>
/// Versions of the terms a user must accept, read from the "Terms" configuration section.
/// The real versions arrive with the owner's legal texts.
/// </summary>
public sealed class TermsOptions
{
    public const string Section = "Terms";

    public string ProviderAgreementVersion { get; set; } = "";
}
