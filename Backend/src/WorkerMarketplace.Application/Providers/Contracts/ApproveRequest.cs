namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>Approves an application, with an optional note.</summary>
public sealed record ApproveRequest(string? Note);
