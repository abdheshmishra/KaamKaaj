namespace WorkerMarketplace.API.Identity.Access;

/// <summary>The provider or company fact a <see cref="ProviderRequirement"/> asks for.</summary>
internal enum ProviderCheck
{
    ApprovedProvider,
    ActiveMembership,
    CanDoJobs,
}
