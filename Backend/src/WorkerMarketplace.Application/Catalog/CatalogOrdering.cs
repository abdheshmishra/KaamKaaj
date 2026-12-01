namespace WorkerMarketplace.Application.Catalog;

/// <summary>Checks a new display order sent by the admin website.</summary>
internal static class CatalogOrdering
{
    /// <summary>True when the list names every existing item exactly once.</summary>
    public static bool NamesEachItemOnce(IReadOnlyList<Guid> orderedIds, IReadOnlyCollection<Guid> existingIds) =>
        orderedIds.Count == existingIds.Count
        && orderedIds.Distinct().Count() == orderedIds.Count
        && orderedIds.All(existingIds.Contains);
}
