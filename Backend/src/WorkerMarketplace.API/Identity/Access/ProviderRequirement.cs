using Microsoft.AspNetCore.Authorization;
using WorkerMarketplace.Application.Abstractions;

namespace WorkerMarketplace.API.Identity.Access;

/// <summary>A provider/company fact from <see cref="IProviderAccess"/>.</summary>
internal sealed class ProviderRequirement(ProviderCheck check) : IAuthorizationRequirement
{
    public ProviderCheck Check { get; } = check;
}
