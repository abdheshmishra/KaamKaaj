using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Catalog.Contracts;
using WorkerMarketplace.Application.Files;
using WorkerMarketplace.Application.Files.Contracts;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Files;

namespace WorkerMarketplace.Application.Catalog;

/// <summary>
/// The public catalog (GET /catalog/*): anonymous and read-only. Only active categories and services are offered for
/// new work; names come in the requested language, falling back to English.
/// </summary>
public sealed class PublicCatalogService(IAppDbContext db, FileService files)
{
    public async Task<CategoryList> CategoriesAsync(string language, CancellationToken ct)
    {
        var storedFiles = db.Set<StoredFile>().AsNoTracking();
        var rows = await (from category in db.Set<ServiceCategory>().AsNoTracking()
                          join file in storedFiles on category.IconFileId equals file.Id into icons
                          from icon in icons.DefaultIfEmpty()
                          where category.IsActive
                          orderby category.SortOrder, category.Id
                          select new { category, icon })
            .ToListAsync(ct)
            .ConfigureAwait(false);
        var items = rows
            .Select(x => new CategoryItem(
                x.category.PublicId,
                Text(language, x.category.NameEn, x.category.NameNe)!,
                x.category.NameEn,
                Text(language, x.category.DescriptionEn, x.category.DescriptionNe),
                IconLink(x.icon),
                x.category.SortOrder))
            .ToList();
        return new CategoryList(items);
    }

    public async Task<CategoryServices> ServicesAsync(Guid categoryId, BookingMode? bookingMode, string language,
        CancellationToken ct)
    {
        var category = await db.Set<ServiceCategory>().AsNoTracking()
            .FirstOrDefaultAsync(c => c.PublicId == categoryId && c.IsActive, ct)
            .ConfigureAwait(false) ?? throw AppException.NotFound();

        var query = db.Set<Service>().AsNoTracking().Where(s => s.CategoryId == category.Id && s.IsActive);
        // "Both" services are offered whichever booking mode is asked for.
        query = bookingMode switch
        {
            BookingMode.Quotation =>
                query.Where(s => s.BookingMode == BookingMode.Quotation || s.BookingMode == BookingMode.Both),
            BookingMode.FixedPrice =>
                query.Where(s => s.BookingMode == BookingMode.FixedPrice || s.BookingMode == BookingMode.Both),
            _ => query,
        };
        var services = await query
            .OrderBy(s => s.SortOrder)
            .ThenBy(s => s.Id)
            .ToListAsync(ct)
            .ConfigureAwait(false);

        var categoryRef = new CategoryRef(category.PublicId, Text(language, category.NameEn, category.NameNe)!,
            Text(language, category.DescriptionEn, category.DescriptionNe));
        var items = services
            .Select(s => new ServiceItem(
                s.PublicId,
                Text(language, s.NameEn, s.NameNe)!,
                Text(language, s.DescriptionEn, s.DescriptionNe),
                s.BookingMode,
                s.PriceBasis,
                s.MinPrice,
                s.MaxPrice,
                Text(language, s.UnitNameEn, s.UnitNameNe),
                s.MinHours))
            .ToList();
        return new CategoryServices(categoryRef, items);
    }

    /// <summary>Inactive services still answer (isActive: false) so old links show "no longer available".</summary>
    public async Task<ServiceDetail> ServiceAsync(Guid serviceId, string language, CancellationToken ct)
    {
        var categories = db.Set<ServiceCategory>().AsNoTracking();
        var row = await (from service in db.Set<Service>().AsNoTracking()
                         join category in categories on service.CategoryId equals category.Id
                         where service.PublicId == serviceId
                         select new { service, category })
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false) ?? throw AppException.NotFound();
        var (s, c) = (row.service, row.category);
        return new ServiceDetail(
            s.PublicId,
            Text(language, s.NameEn, s.NameNe)!,
            new CategoryRef(c.PublicId, Text(language, c.NameEn, c.NameNe)!),
            Text(language, s.DescriptionEn, s.DescriptionNe),
            Text(language, s.WhatsIncludedEn, s.WhatsIncludedNe),
            s.BookingMode,
            s.PriceBasis,
            s.MinPrice,
            s.MaxPrice,
            Text(language, s.UnitNameEn, s.UnitNameNe),
            s.MinHours,
            s.DefaultDurationMinutes,
            s.MaxQuantity,
            s.VisitFee,
            s.InspectionFee,
            Text(language, s.FeeDisclosureEn, s.FeeDisclosureNe),
            IsActive: s.IsActive && c.IsActive);
    }

    /// <summary>Matches English and Nepali names (case-insensitive). Only active items in active categories.</summary>
    public async Task<CatalogSearchResult> SearchAsync(string q, int limit, string language, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(q);
        var pattern = "%" + EscapeLike(q.Trim()) + "%";
        var categories = await db.Set<ServiceCategory>().AsNoTracking()
            .Where(c => c.IsActive
                        && (EF.Functions.Like(c.NameEn, pattern, "\\") || EF.Functions.Like(c.NameNe!, pattern, "\\")))
            .OrderBy(c => c.SortOrder)
            .Take(limit)
            .ToListAsync(ct)
            .ConfigureAwait(false);
        var services = await (from service in db.Set<Service>().AsNoTracking()
                              join category in db.Set<ServiceCategory>().AsNoTracking()
                                  on service.CategoryId equals category.Id
                              where service.IsActive
                                    && category.IsActive
                                    && (EF.Functions.Like(service.NameEn, pattern, "\\")
                                        || EF.Functions.Like(service.NameNe!, pattern, "\\"))
                              orderby category.SortOrder, service.SortOrder
                              select new { service, category })
            .Take(limit)
            .ToListAsync(ct)
            .ConfigureAwait(false);

        var categoryItems = categories
            .Select(c => new SearchCategory(c.PublicId, Text(language, c.NameEn, c.NameNe)!))
            .ToList();
        var serviceItems = services
            .Select(x => new SearchService(
                x.service.PublicId,
                Text(language, x.service.NameEn, x.service.NameNe)!,
                Text(language, x.category.NameEn, x.category.NameNe)!,
                x.service.BookingMode,
                x.service.PriceBasis,
                x.service.MinPrice,
                x.service.MaxPrice))
            .ToList();
        return new CatalogSearchResult(categoryItems, serviceItems);
    }

    /// <summary>Nepali when asked for and present; otherwise English.</summary>
    public static string? Text(string language, string? english, string? nepali) =>
        language == "ne" && !string.IsNullOrWhiteSpace(nepali) ? nepali : english;

    /// <summary>A link to the icon, or null when there is none or it has not passed the safety check.</summary>
    private FileLink? IconLink(StoredFile? icon) =>
        icon is { ScanStatus: FileScanStatus.Clean, DeletedAt: null } ? files.Link(icon) : null;

    private static string EscapeLike(string text) =>
        text.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal)
            .Replace("[", "\\[", StringComparison.Ordinal);
}
