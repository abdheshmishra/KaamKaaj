using WorkerMarketplace.Application.Abstractions;

namespace WorkerMarketplace.Infrastructure.Services;

/// <summary>
/// Default until sign-in exists: nobody is signed in. The API replaces this with the signed-in user
/// when authentication is added.
/// </summary>
internal sealed class NoCurrentUser : ICurrentUser
{
    public long? UserId => null;

    public string? Role => null;
}
