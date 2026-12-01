using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Files;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Files;

namespace WorkerMarketplace.Application.Catalog;

// GET /catalog/* (API_AUTH_CATALOG_PROVIDERS §3). Anonymous and read-only. Only active categories/services are offered
// for new work; names come in the requested language with English fallback (FR-LOC-002).

public sealed record CategoryItem(Guid CategoryId, string Name, string NameEn, string? Description, FileLink? Icon, int SortOrder);

public sealed record CategoryList(IReadOnlyList<CategoryItem> Items);

public sealed record CategoryRef(Guid CategoryId, string Name, string? Description = null);

public sealed record ServiceItem(Guid ServiceId, string Name, string? Description, BookingMode BookingMode,
    PriceBasis? PriceBasis, decimal? MinPrice, decimal? MaxPrice, string? UnitName, decimal? MinHours);

public sealed record CategoryServices(CategoryRef Category, IReadOnlyList<ServiceItem> Items);

public sealed record ServiceDetail(Guid ServiceId, string Name, CategoryRef Category, string? Description,
    string? WhatsIncluded, BookingMode BookingMode, PriceBasis? PriceBasis, decimal? MinPrice, decimal? MaxPrice,
    string? UnitName, decimal? MinHours, short DefaultDurationMinutes, short MaxQuantity, decimal? VisitFee,
    decimal? InspectionFee, string? FeeDisclosure, bool IsActive);

public sealed record SearchCategory(Guid CategoryId, string Name);

public sealed record SearchService(Guid ServiceId, string Name, string CategoryName, BookingMode BookingMode,
    PriceBasis? PriceBasis, decimal? MinPrice, decimal? MaxPrice);

public sealed record CatalogSearchResult(IReadOnlyList<SearchCategory> Categories, IReadOnlyList<SearchService> Services);

public sealed class PublicCatalog(IAppDbContext db, FileService files)
{
    public async Task<CategoryList> CategoriesAsync(string language, CancellationToken ct)
    {
        var rows = await (from c in db.Set<ServiceCategory>().AsNoTracking()
                          join f in db.Set<StoredFile>().AsNoTracking() on c.IconFileId equals f.Id into icons
                          from f in icons.DefaultIfEmpty()
                          where c.IsActive
                          orderby c.SortOrder, c.Id
                          select new { c, f }).ToListAsync(ct).ConfigureAwait(false);
        return new CategoryList(rows.Select(x => new CategoryItem(x.c.PublicId, Text(language, x.c.NameEn, x.c.NameNe)!, x.c.NameEn,
            Text(language, x.c.DescriptionEn, x.c.DescriptionNe),
            x.f is { ScanStatus: FileScanStatus.Clean, DeletedAtUtc: null } ? files.Link(x.f) : null, x.c.SortOrder)).ToList());
    }

    public async Task<CategoryServices> ServicesAsync(Guid categoryId, BookingMode? bookingMode, string language, CancellationToken ct)
    {
        var category = await db.Set<ServiceCategory>().AsNoTracking()
            .FirstOrDefaultAsync(c => c.PublicId == categoryId && c.IsActive, ct).ConfigureAwait(false)
            ?? throw AppException.NotFound();

        var query = db.Set<Service>().AsNoTracking().Where(s => s.CategoryId == category.Id && s.IsActive);
        query = bookingMode switch
        {
            BookingMode.Quotation => query.Where(s => s.BookingMode == BookingMode.Quotation || s.BookingMode == BookingMode.Both),
            BookingMode.FixedPrice => query.Where(s => s.BookingMode == BookingMode.FixedPrice || s.BookingMode == BookingMode.Both),
            _ => query,
        };
        var rows = await query.OrderBy(s => s.SortOrder).ThenBy(s => s.Id).ToListAsync(ct).ConfigureAwait(false);

        return new CategoryServices(
            new CategoryRef(category.PublicId, Text(language, category.NameEn, category.NameNe)!,
                Text(language, category.DescriptionEn, category.DescriptionNe)),
            rows.Select(s => new ServiceItem(s.PublicId, Text(language, s.NameEn, s.NameNe)!,
                Text(language, s.DescriptionEn, s.DescriptionNe), s.BookingMode, s.PriceBasis, s.MinPrice, s.MaxPrice,
                Text(language, s.UnitNameEn, s.UnitNameNe), s.MinHours)).ToList());
    }

    /// <summary>Inactive services still answer (isActive: false) so old links show "no longer available".</summary>
    public async Task<ServiceDetail> ServiceAsync(Guid serviceId, string language, CancellationToken ct)
    {
        var row = await (from sv in db.Set<Service>().AsNoTracking()
                         join cat in db.Set<ServiceCategory>().AsNoTracking() on sv.CategoryId equals cat.Id
                         where sv.PublicId == serviceId
                         select new { sv, cat }).FirstOrDefaultAsync(ct).ConfigureAwait(false)
                  ?? throw AppException.NotFound();
        var (s, c) = (row.sv, row.cat);
        return new ServiceDetail(s.PublicId, Text(language, s.NameEn, s.NameNe)!,
            new CategoryRef(c.PublicId, Text(language, c.NameEn, c.NameNe)!),
            Text(language, s.DescriptionEn, s.DescriptionNe), Text(language, s.WhatsIncludedEn, s.WhatsIncludedNe),
            s.BookingMode, s.PriceBasis, s.MinPrice, s.MaxPrice, Text(language, s.UnitNameEn, s.UnitNameNe), s.MinHours,
            s.DefaultDurationMinutes, s.MaxQuantity, s.VisitFee, s.InspectionFee,
            Text(language, s.FeeDisclosureEn, s.FeeDisclosureNe), IsActive: s.IsActive && c.IsActive);
    }

    /// <summary>Matches English and Nepali names (case-insensitive). Only active items in active categories.</summary>
    public async Task<CatalogSearchResult> SearchAsync(string q, int limit, string language, CancellationToken ct)
    {
        var pattern = "%" + EscapeLike(q.Trim()) + "%";
        var categories = await db.Set<ServiceCategory>().AsNoTracking()
            .Where(c => c.IsActive && (EF.Functions.Like(c.NameEn, pattern, "\\") || EF.Functions.Like(c.NameNe!, pattern, "\\")))
            .OrderBy(c => c.SortOrder).Take(limit).ToListAsync(ct).ConfigureAwait(false);
        var services = await (from s in db.Set<Service>().AsNoTracking()
                              join c in db.Set<ServiceCategory>().AsNoTracking() on s.CategoryId equals c.Id
                              where s.IsActive && c.IsActive
                                    && (EF.Functions.Like(s.NameEn, pattern, "\\") || EF.Functions.Like(s.NameNe!, pattern, "\\"))
                              orderby c.SortOrder, s.SortOrder
                              select new { s, c }).Take(limit).ToListAsync(ct).ConfigureAwait(false);

        return new CatalogSearchResult(
            categories.Select(c => new SearchCategory(c.PublicId, Text(language, c.NameEn, c.NameNe)!)).ToList(),
            services.Select(x => new SearchService(x.s.PublicId, Text(language, x.s.NameEn, x.s.NameNe)!,
                Text(language, x.c.NameEn, x.c.NameNe)!, x.s.BookingMode, x.s.PriceBasis, x.s.MinPrice, x.s.MaxPrice)).ToList());
    }

    /// <summary>Nepali when asked for and present; otherwise English.</summary>
    public static string? Text(string language, string? en, string? ne) =>
        language == "ne" && !string.IsNullOrWhiteSpace(ne) ? ne : en;

    private static string EscapeLike(string text) =>
        text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal).Replace("[", "\\[", StringComparison.Ordinal);
}
