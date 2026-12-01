namespace WorkerMarketplace.Application.Providers.Contracts;

/// <summary>A person shown by name, for example the reviewer of an application.</summary>
public sealed record PersonRef(Guid UserPublicId, string? Name);
