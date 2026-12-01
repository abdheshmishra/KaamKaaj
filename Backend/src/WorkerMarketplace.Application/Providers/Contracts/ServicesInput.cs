namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>The services step: what the applicant offers, their experience and optional evidence.</summary>
public sealed record ServicesInput(IReadOnlyList<ServicePick>? Services, int? ExperienceYears,
    IReadOnlyList<EvidenceInput>? Evidence);

public sealed record ServicePick(Guid? ServiceId);

public sealed record EvidenceInput(string? Kind, Guid? UploadId);
