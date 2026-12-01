namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>A day off or a range of days off (scope Self or Company).</summary>
public sealed record DayOffInput(string? Scope, DateOnly? FromDate, DateOnly? ToDate, string? Note);
