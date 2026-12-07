using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Providers.Contracts;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

/// <summary>Reads used wherever a provider or company is shown: its current labels.</summary>
internal static class ProviderBadgeQueries
{
    /// <summary>Labels not taken away, oldest first, with the category name for skill labels.</summary>
    public static Task<List<BadgeItem>> ActiveBadgesAsync(this IAppDbContext db, long providerId,
        CancellationToken ct) =>
        (from badge in db.Set<ProviderBadge>().AsNoTracking()
         join category in db.Set<ServiceCategory>().AsNoTracking() on badge.CategoryId equals category.Id into categories
         from category in categories.DefaultIfEmpty()
         where badge.ProviderId == providerId && badge.RevokedAt == null
         orderby badge.Id
         select new BadgeItem(badge.PublicId, badge.Badge, category == null ? null : category.NameEn))
        .ToListAsync(ct);
}
