using WorkerMarketplace.Application.Abstractions;

namespace WorkerMarketplace.Infrastructure.Services;

/// <summary>
/// Default until the provider tables exist (next phase): nobody is an approved provider or company member yet,
/// so provider and company actions are refused (safe default, D-043).
/// </summary>
internal sealed class NoProviderData : IProviderAccess
{
    public Task<bool> IsApprovedProviderAsync(long userId, CancellationToken cancellationToken) => Task.FromResult(false);

    public Task<bool> HasActiveMembershipAsync(long userId, CancellationToken cancellationToken) => Task.FromResult(false);

    public Task<bool> CanDoJobsAsync(long userId, CancellationToken cancellationToken) => Task.FromResult(false);
}
