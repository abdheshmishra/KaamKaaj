using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>Starts an application of the given kind (Individual, Company, Member or IdChange).</summary>
public sealed record StartApplicationRequest(ApplicationType? Type);
