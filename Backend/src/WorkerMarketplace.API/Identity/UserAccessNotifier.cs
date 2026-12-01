using WorkerMarketplace.Application.Abstractions;

namespace WorkerMarketplace.API.Identity;

/// <summary>Forgets the cached access facts of a user whose roles/status/permissions changed.</summary>
internal sealed class UserAccessNotifier(IUserAccessCache cache) : IUserAccessNotifier
{
    public void Changed(Guid userPublicId) => cache.Forget(userPublicId);
}
