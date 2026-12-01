namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>One checklist result recorded by a reviewer.</summary>
public sealed record CheckRequest(string? CheckCode, bool? Passed, string? Note);
