namespace WorkerMarketplace.Application.Identity;

/// <summary>The first admin's account and the one-time token they use to choose a password.</summary>
public sealed record FirstAdminResult(Guid UserId, string SetUpToken, DateTime ExpiresAt);
