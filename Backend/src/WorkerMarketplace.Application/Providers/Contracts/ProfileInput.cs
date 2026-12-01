namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>Changes to the profile photo and bios.</summary>
public sealed record ProfileInput(Guid? PhotoUploadId, bool? RemovePhoto, string? BioEn, string? BioNe);
