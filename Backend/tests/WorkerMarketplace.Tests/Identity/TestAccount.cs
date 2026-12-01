namespace WorkerMarketplace.Tests.Identity;

/// <summary>A signed-in test user: database rows plus a real access token and refresh token.</summary>
public sealed record TestAccount(long UserId, Guid PublicId, Guid SessionId, string AccessToken, string RefreshToken);
