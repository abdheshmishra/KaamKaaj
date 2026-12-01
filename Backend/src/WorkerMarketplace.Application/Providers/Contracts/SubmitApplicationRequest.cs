namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>Submits an application, accepting the provider agreement version shown to the applicant.</summary>
public sealed record SubmitApplicationRequest(string? ProviderAgreementVersion, bool? ConfirmInformationTrue);
