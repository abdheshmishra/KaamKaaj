namespace WorkerMarketplace.Application.Companies.Contracts;

/// <summary>Why the member is leaving; kept in the audit log.</summary>
public sealed record DeactivateMemberRequest(string? Reason);
