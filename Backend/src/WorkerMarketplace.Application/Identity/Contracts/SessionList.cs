using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity.Contracts;

/// <summary>Answer to GET /auth/sessions: the caller's devices that are still signed in.</summary>
public sealed record SessionList(IReadOnlyList<SessionItem> Items);

/// <summary>One signed-in device.</summary>
public sealed record SessionItem(
    Guid SessionId,
    ClientApp App,
    string? DeviceName,
    string? Platform,
    RoleId ActiveRole,
    DateTime CreatedAtUtc,
    DateTime LastSeenAtUtc,
    bool IsCurrent);
