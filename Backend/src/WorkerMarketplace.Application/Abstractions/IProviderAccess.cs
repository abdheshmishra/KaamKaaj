namespace WorkerMarketplace.Application.Abstractions;

/// <summary>
/// Provider and company facts that access rules need. The provider module implements this when its
/// tables exist; until then the default answers "no" to everything, so provider-only actions stay closed.
/// </summary>
public interface IProviderAccess
{
    /// <summary>
    /// The user's own provider (individual, or the company they administer) is Approved and not suspended.
    /// </summary>
    Task<bool> IsApprovedProviderAsync(long userId, CancellationToken cancellationToken);

    /// <summary>The user has an active company membership (CompanyMember role is usable).</summary>
    Task<bool> HasActiveMembershipAsync(long userId, CancellationToken cancellationToken);

    /// <summary>The user can be given jobs: approved individual, assignable company admin, or active member.</summary>
    Task<bool> CanDoJobsAsync(long userId, CancellationToken cancellationToken);
}
