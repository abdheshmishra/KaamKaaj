namespace WorkerMarketplace.Application.Abstractions;

/// <summary>
/// Tells the sign-in layer that a user's roles, status or permissions changed, so the change applies on their very
/// next request instead of after the short cache time (D-043).
/// </summary>
public interface IUserAccessNotifier
{
    void Changed(Guid userPublicId);
}
