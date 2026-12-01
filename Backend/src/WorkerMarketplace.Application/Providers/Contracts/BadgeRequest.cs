namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>Records a skill check for one category; the label is granted only when it was passed.</summary>
public sealed record BadgeRequest(string? Badge, Guid? CategoryId, string? CheckType, DateOnly? CheckedOn,
    string? Outcome, string? EvidenceNote);
