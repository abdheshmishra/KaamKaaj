namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>The recorded checklist result.</summary>
public sealed record CheckResult(string CheckCode, bool Passed, DateTime CheckedAtUtc);
