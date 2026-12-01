namespace WorkerMarketplace.Application.Identity.Contracts;

/// <summary>Body of POST /auth/refresh. Mobile apps send the token here; web apps use the cookie instead.</summary>
public sealed record RefreshRequest(string? RefreshToken);
