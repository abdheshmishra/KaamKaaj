namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>New weekly hours, or (for a company member) a switch back to the company's hours.</summary>
public sealed record AvailabilityUpdate(IReadOnlyList<DayInput>? Weekly, bool? FollowCompanyHours);
