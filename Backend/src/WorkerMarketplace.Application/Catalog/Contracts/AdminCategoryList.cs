namespace WorkerMarketplace.Application.Catalog;

/// <summary>All categories in display order, with the ETag a reorder must send back.</summary>
public sealed record AdminCategoryList(IReadOnlyList<AdminCategory> Items, string ListEtag);
