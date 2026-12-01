namespace WorkerMarketplace.Application.Catalog;

/// <summary>A short reference to a category inside another answer.</summary>
public sealed record CategoryRef(Guid CategoryId, string Name, string? Description = null);
