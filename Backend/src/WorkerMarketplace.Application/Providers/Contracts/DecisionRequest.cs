using WorkerMarketplace.Application.Common;

namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>Rejects an application or asks for changes; the reason is shown to the applicant.</summary>
public sealed record DecisionRequest(ReasonBlock? Reason);
