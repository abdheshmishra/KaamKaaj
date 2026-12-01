using WorkerMarketplace.Application.Abstractions;

namespace WorkerMarketplace.Infrastructure.Services;

/// <summary>Default outside the web API (nothing is cached there).</summary>
internal sealed class NoAccessNotifier : IUserAccessNotifier
{
    public void Changed(Guid userPublicId)
    {
    }
}
