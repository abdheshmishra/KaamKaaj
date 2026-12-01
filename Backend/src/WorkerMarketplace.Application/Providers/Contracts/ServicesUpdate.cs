namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>The full list of services a provider offers, with rates for newly added fixed-price services.</summary>
public sealed record ServicesUpdate(IReadOnlyList<ServiceChoice>? Services, int? ExperienceYears);

public sealed record ServiceChoice(Guid? ServiceId, decimal? Rate);
