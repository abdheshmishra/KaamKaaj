namespace WorkerMarketplace.Application.Companies.Contracts;

/// <summary>A pending invitation for the signed-in user's phone, shown as a banner in the provider app.</summary>
public sealed record PendingInvitationRef(Guid InvitationId, string CompanyTradeName, DateTime ExpiresAtUtc);
