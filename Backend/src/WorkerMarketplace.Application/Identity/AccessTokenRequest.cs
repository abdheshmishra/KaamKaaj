using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity;

/// <summary>What goes into an access token.</summary>
public sealed record AccessTokenRequest(
    Guid UserId,
    Guid SessionId,
    RoleId ActiveRole,
    string Language,
    IReadOnlyList<string> Permissions);
