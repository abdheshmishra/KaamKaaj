using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Discovery;

/// <summary>
/// Providers with everything about their working time except bookings: weekly hours and days off (by provider and
/// member; member null = the provider's own), and each company's members who can take jobs. Days off are loaded for
/// <see cref="DaysOffFrom"/> to <see cref="DaysOffTo"/>. Read-only once made, so it can be shared.
/// </summary>
internal sealed record ProviderRoster(
    IReadOnlyList<CandidateProvider> Candidates,
    ILookup<(long ProviderId, long? MemberUserId), AvailabilityRule> Hours,
    ILookup<(long ProviderId, long? MemberUserId), DateOnly> DaysOff,
    ILookup<long, long> MembersOf,
    DateOnly DaysOffFrom,
    DateOnly DaysOffTo);
