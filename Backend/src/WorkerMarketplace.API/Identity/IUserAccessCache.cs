namespace WorkerMarketplace.API.Identity;

/// <summary>
/// Short-lived (60 s) cache of <see cref="UserAccess"/>. Code that changes a user's status, roles or permissions calls
/// <see cref="Forget"/> so the change applies on the very next request.
/// </summary>
public interface IUserAccessCache
{
    Task<UserAccess?> GetAsync(Guid userPublicId, IServiceProvider services, CancellationToken cancellationToken);

    void Forget(Guid userPublicId);
}
