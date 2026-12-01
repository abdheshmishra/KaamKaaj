using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Files;

namespace WorkerMarketplace.Application.Catalog;

/// <summary>
/// Admin catalog editing (API_PAYMENTS_ADMIN_SUPPORT §6, FR-CAT-001…011). New categories/services start Inactive.
/// Activation needs a Nepali name (UX-38) and, for fixed-price services, a price range (UX-39) — the database checks it
/// too. Every change is audited; edits need the current ETag (If-Match).
/// </summary>
public sealed class CatalogAdmin(IAppDbContext db, ICurrentUser currentUser, AuditTrail audit, Files.FileService files)
{
    public const string NepaliNameRequired = "NEPALI_NAME_REQUIRED";
    public const string PriceRangeRequired = "PRICE_RANGE_REQUIRED";
    public const string CategoryInactive = "CATEGORY_INACTIVE";

    // ---------- categories ----------

    public async Task<AdminCategoryList> CategoriesAsync(bool includeCommission, CancellationToken ct)
    {
        var categories = await db.Set<ServiceCategory>().AsNoTracking().OrderBy(c => c.SortOrder).ThenBy(c => c.Id)
            .ToListAsync(ct).ConfigureAwait(false);
        var counts = await db.Set<Service>().AsNoTracking().GroupBy(s => s.CategoryId)
            .Select(g => new { g.Key, Total = g.Count(), Active = g.Count(s => s.IsActive) })
            .ToDictionaryAsync(x => x.Key, ct).ConfigureAwait(false);
        var commission = includeCommission
            ? await db.Set<CommissionRule>().AsNoTracking().Where(r => r.EffectiveToUtc == null)
                .ToDictionaryAsync(r => r.CategoryId, r => (decimal?)r.CommissionPercent, ct).ConfigureAwait(false)
            : [];

        var iconIds = categories.Where(c => c.IconFileId != null).Select(c => c.IconFileId!.Value).ToList();
        var icons = await db.Set<StoredFile>().AsNoTracking().Where(f => iconIds.Contains(f.Id))
            .ToDictionaryAsync(f => f.Id, f => f.PublicId, ct).ConfigureAwait(false);
        var items = categories.Select(c => new AdminCategory(c.PublicId, c.NameEn, c.NameNe, c.DescriptionEn, c.DescriptionNe,
            c.IconFileId is { } fid ? icons.GetValueOrDefault(fid) : null, c.SortOrder, c.IsActive,
            counts.TryGetValue(c.Id, out var n) ? n.Active : 0, counts.TryGetValue(c.Id, out var t) ? t.Total : 0,
            commission.GetValueOrDefault(c.Id), Concurrency.ETag(c.RowVersion))).ToList();
        return new AdminCategoryList(items, Concurrency.ListETag(categories.Select(c => ((long)c.Id, c.RowVersion))));
    }

    public async Task<AdminCategory> CreateCategoryAsync(CategoryInput input, CancellationToken ct)
    {
        var categories = db.Set<ServiceCategory>();
        await CheckCategoryNamesAsync(input, exceptId: null, ct).ConfigureAwait(false);
        var nextOrder = (await categories.MaxAsync(c => (int?)c.SortOrder, ct).ConfigureAwait(false) ?? 0) + 1;
        var category = new ServiceCategory { SortOrder = nextOrder, IsActive = false };
        Apply(category, input);
        var icon = await IconAsync(input.IconUploadId, null, ct).ConfigureAwait(false);
        category.IconFileId = icon?.Id;
        categories.Add(category);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        audit.Add("catalog.category.create", "ServiceCategory", category.PublicId.ToString(), currentUser.UserId, Actor,
            after: Snapshot(category));
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        return ToAdmin(category, 0, 0, icon?.PublicId) with
        {
            Warnings = category.DescriptionNe is null ? ["NEPALI_DESCRIPTION_MISSING"] : null,
        };
    }

    public async Task<AdminCategory> UpdateCategoryAsync(Guid id, CategoryInput input, string? ifMatch, CancellationToken ct)
    {
        var category = await FindCategoryAsync(id, ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, Concurrency.ETag(category.RowVersion));
        await CheckCategoryNamesAsync(input, category.Id, ct).ConfigureAwait(false);
        if (category.IsActive && string.IsNullOrWhiteSpace(input.NameNe))
        {
            throw Blocked(new Dictionary<string, string[]> { ["nameNe"] = [NepaliNameRequired] }, NepaliNameRequired,
                "An active category needs a Nepali name.");
        }

        var before = Snapshot(category);
        Apply(category, input);
        var icon = await IconAsync(input.IconUploadId, category.IconFileId, ct).ConfigureAwait(false);
        category.IconFileId = icon?.Id;
        audit.Add("catalog.category.update", "ServiceCategory", category.PublicId.ToString(), currentUser.UserId, Actor,
            after: Snapshot(category), before: before);
        await SaveAsync(ct).ConfigureAwait(false);
        var (active, total) = await ServiceCountsAsync(category.Id, ct).ConfigureAwait(false);
        return ToAdmin(category, active, total, icon?.PublicId);
    }

    public async Task<AdminCategoryList> ReorderCategoriesAsync(IReadOnlyList<Guid> orderedIds, string? ifMatch, CancellationToken ct)
    {
        var categories = await db.Set<ServiceCategory>().ToListAsync(ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, Concurrency.ListETag(categories.Select(c => ((long)c.Id, c.RowVersion))));
        if (orderedIds.Count != categories.Count || orderedIds.Distinct().Count() != orderedIds.Count
            || !orderedIds.All(id => categories.Any(c => c.PublicId == id)))
        {
            throw Validation("orderedIds", "Every category must appear exactly once.");
        }

        for (var i = 0; i < orderedIds.Count; i++)
        {
            categories.Single(c => c.PublicId == orderedIds[i]).SortOrder = i + 1;
        }

        audit.Add("catalog.category.reorder", "ServiceCategory", "all", currentUser.UserId, Actor, after: new { orderedIds });
        await SaveAsync(ct).ConfigureAwait(false);
        return await CategoriesAsync(includeCommission: false, ct).ConfigureAwait(false);
    }

    public async Task<StateResult> SetCategoryActiveAsync(Guid id, bool activate, ReasonBlock reason, string? ifMatch,
        CancellationToken ct)
    {
        var category = await FindCategoryAsync(id, ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, Concurrency.ETag(category.RowVersion));
        if (category.IsActive == activate)
        {
            throw new AppException(ErrorKind.Conflict, ErrorCodes.AlreadyInState,
                activate ? "This category is already active." : "This category is already inactive.");
        }

        if (activate && string.IsNullOrWhiteSpace(category.NameNe))
        {
            throw Blocked(new Dictionary<string, string[]> { ["nameNe"] = [NepaliNameRequired] }, ErrorCodes.ActivationBlocked,
                "Add a Nepali name before activating.");
        }

        category.IsActive = activate;
        audit.Add(activate ? "catalog.category.activate" : "catalog.category.deactivate", "ServiceCategory",
            category.PublicId.ToString(), currentUser.UserId, Actor, after: new { isActive = activate }, note: reason.Text);
        await SaveAsync(ct).ConfigureAwait(false);

        // Existing bookings continue; there are none until the booking engine exists (Phase 4).
        return activate
            ? new StateResult(true) { CategoryPublicId = category.PublicId }
            : new StateResult(false)
            {
                CategoryPublicId = category.PublicId,
                ActiveBookingsContinuing = 0,
                BookingsDrillDown = new DrillDown("bookings", $"categoryId={category.PublicId}&active=true"),
            };
    }

    // ---------- services ----------

    public async Task<AdminServiceList> ServicesAsync(Guid? categoryId, bool? active, string? name, CancellationToken ct)
    {
        var query = from s in db.Set<Service>().AsNoTracking()
                    join c in db.Set<ServiceCategory>().AsNoTracking() on s.CategoryId equals c.Id
                    select new { s, c };
        if (categoryId is { } cid)
        {
            query = query.Where(x => x.c.PublicId == cid);
        }

        if (active is { } a)
        {
            query = query.Where(x => x.s.IsActive == a);
        }

        if (!string.IsNullOrWhiteSpace(name))
        {
            var n = name.Trim();
            query = query.Where(x => x.s.NameEn.Contains(n) || (x.s.NameNe != null && x.s.NameNe.Contains(n)));
        }

        var rows = await query.OrderBy(x => x.c.SortOrder).ThenBy(x => x.s.SortOrder).ToListAsync(ct).ConfigureAwait(false);
        return new AdminServiceList(rows.Select(x => new AdminServiceItem(x.s.PublicId, x.c.PublicId, x.s.NameEn, x.s.NameNe,
            x.s.BookingMode, x.s.PriceBasis, x.s.MinPrice, x.s.MaxPrice, x.s.VisitFee, x.s.IsActive, BlockedBy(x.s),
            x.s.SortOrder, Concurrency.ETag(x.s.RowVersion))).ToList());
    }

    public async Task<AdminServiceDetail> ServiceAsync(Guid id, CancellationToken ct)
    {
        var service = await FindServiceAsync(id, ct).ConfigureAwait(false);
        var categoryPublicId = await db.Set<ServiceCategory>().Where(c => c.Id == service.CategoryId).Select(c => c.PublicId)
            .SingleAsync(ct).ConfigureAwait(false);
        return ToDetail(service, categoryPublicId);
    }

    public async Task<AdminServiceDetail> CreateServiceAsync(ServiceInput input, CancellationToken ct)
    {
        var category = await FindCategoryAsync(input.CategoryId!.Value, ct, asValidation: true).ConfigureAwait(false);
        await CheckServiceNamesAsync(input, category.Id, exceptId: null, ct).ConfigureAwait(false);
        var services = db.Set<Service>();
        var nextOrder = (await services.Where(s => s.CategoryId == category.Id).MaxAsync(s => (int?)s.SortOrder, ct)
            .ConfigureAwait(false) ?? 0) + 1;
        var service = new Service { CategoryId = category.Id, SortOrder = nextOrder, IsActive = false };
        Apply(service, input);
        services.Add(service);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        audit.Add("catalog.service.create", "Service", service.PublicId.ToString(), currentUser.UserId, Actor, after: Snapshot(service));
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return ToDetail(service, category.PublicId);
    }

    public async Task<AdminServiceDetail> UpdateServiceAsync(Guid id, ServiceInput input, string? ifMatch, CancellationToken ct)
    {
        var service = await FindServiceAsync(id, ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, Concurrency.ETag(service.RowVersion));
        var category = await FindCategoryAsync(input.CategoryId!.Value, ct, asValidation: true).ConfigureAwait(false);
        await CheckServiceNamesAsync(input, category.Id, service.Id, ct).ConfigureAwait(false);
        if (service.IsActive && string.IsNullOrWhiteSpace(input.NameNe))
        {
            throw Blocked(new Dictionary<string, string[]> { ["nameNe"] = [NepaliNameRequired] }, NepaliNameRequired,
                "An active service needs a Nepali name.");
        }

        var before = Snapshot(service);
        if (service.CategoryId != category.Id)
        {
            service.CategoryId = category.Id;
            service.SortOrder = (await db.Set<Service>().Where(s => s.CategoryId == category.Id).MaxAsync(s => (int?)s.SortOrder, ct)
                .ConfigureAwait(false) ?? 0) + 1;
        }

        Apply(service, input);
        if (service.IsActive && BlockedBy(service).Count > 0)
        {
            throw Blocked(BlockedBy(service).ToDictionary(c => c == PriceRangeRequired ? "priceBasis" : "nameNe", c => new[] { c }),
                ErrorCodes.ActivationBlocked, "This change would leave an active service incomplete.");
        }

        audit.Add("catalog.service.update", "Service", service.PublicId.ToString(), currentUser.UserId, Actor,
            after: Snapshot(service), before: before);
        await SaveAsync(ct).ConfigureAwait(false);
        return ToDetail(service, category.PublicId);
    }

    public async Task<AdminServiceList> ReorderServicesAsync(Guid categoryId, IReadOnlyList<Guid> orderedIds, string? ifMatch,
        CancellationToken ct)
    {
        var category = await FindCategoryAsync(categoryId, ct, asValidation: true).ConfigureAwait(false);
        var services = await db.Set<Service>().Where(s => s.CategoryId == category.Id).ToListAsync(ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, Concurrency.ListETag(services.Select(s => ((long)s.Id, s.RowVersion))));
        if (orderedIds.Count != services.Count || orderedIds.Distinct().Count() != orderedIds.Count
            || !orderedIds.All(id => services.Any(s => s.PublicId == id)))
        {
            throw Validation("orderedIds", "List exactly the services of this category, each once.");
        }

        for (var i = 0; i < orderedIds.Count; i++)
        {
            services.Single(s => s.PublicId == orderedIds[i]).SortOrder = i + 1;
        }

        audit.Add("catalog.service.reorder", "ServiceCategory", category.PublicId.ToString(), currentUser.UserId, Actor,
            after: new { orderedIds });
        await SaveAsync(ct).ConfigureAwait(false);
        return await ServicesAsync(categoryId, null, null, ct).ConfigureAwait(false);
    }

    /// <summary>The ETag a reorder of this category's services must send.</summary>
    public async Task<string> ServicesListETagAsync(Guid categoryId, CancellationToken ct)
    {
        var category = await FindCategoryAsync(categoryId, ct, asValidation: true).ConfigureAwait(false);
        var services = await db.Set<Service>().AsNoTracking().Where(s => s.CategoryId == category.Id)
            .Select(s => new { s.Id, s.RowVersion }).ToListAsync(ct).ConfigureAwait(false);
        return Concurrency.ListETag(services.Select(s => ((long)s.Id, s.RowVersion)));
    }

    public async Task<StateResult> SetServiceActiveAsync(Guid id, bool activate, ReasonBlock reason, string? ifMatch,
        CancellationToken ct)
    {
        var service = await FindServiceAsync(id, ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, Concurrency.ETag(service.RowVersion));
        if (service.IsActive == activate)
        {
            throw new AppException(ErrorKind.Conflict, ErrorCodes.AlreadyInState,
                activate ? "This service is already active." : "This service is already inactive.");
        }

        if (activate)
        {
            var blocked = BlockedBy(service);
            if (blocked.Count > 0)
            {
                throw Blocked(blocked.ToDictionary(c => c == PriceRangeRequired ? "minPrice" : "nameNe", c => new[] { c }),
                    ErrorCodes.ActivationBlocked, "Complete the service before activating it.");
            }

            var categoryActive = await db.Set<ServiceCategory>().Where(c => c.Id == service.CategoryId).Select(c => c.IsActive)
                .SingleAsync(ct).ConfigureAwait(false);
            if (!categoryActive)
            {
                throw new AppException(ErrorKind.Conflict, CategoryInactive, "Activate the category first.");
            }
        }

        service.IsActive = activate;
        audit.Add(activate ? "catalog.service.activate" : "catalog.service.deactivate", "Service", service.PublicId.ToString(),
            currentUser.UserId, Actor, after: new { isActive = activate }, note: reason.Text);
        await SaveAsync(ct).ConfigureAwait(false);
        return activate
            ? new StateResult(true)
            : new StateResult(false)
            {
                ActiveBookingsContinuing = 0,
                BookingsDrillDown = new DrillDown("bookings", $"serviceId={service.PublicId}&active=true"),
            };
    }

    // ---------- helpers ----------

    private string Actor => currentUser.Role ?? "Staff";

    /// <summary>What still stops a service from being activated.</summary>
    internal static List<string> BlockedBy(Service s)
    {
        var blocked = new List<string>();
        if (string.IsNullOrWhiteSpace(s.NameNe))
        {
            blocked.Add(NepaliNameRequired);
        }

        if (s.BookingMode != BookingMode.Quotation && (s.PriceBasis is null || s.MinPrice is null || s.MaxPrice is null))
        {
            blocked.Add(PriceRangeRequired);
        }

        return blocked;
    }

    private async Task SaveAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw Concurrency.Changed(); // someone saved between our check and our save
        }
    }

    private async Task<ServiceCategory> FindCategoryAsync(Guid id, CancellationToken ct, bool asValidation = false) =>
        await db.Set<ServiceCategory>().FirstOrDefaultAsync(c => c.PublicId == id, ct).ConfigureAwait(false)
        ?? throw (asValidation ? Validation("categoryId", "Unknown category.") : AppException.NotFound());

    private async Task<Service> FindServiceAsync(Guid id, CancellationToken ct) =>
        await db.Set<Service>().FirstOrDefaultAsync(s => s.PublicId == id, ct).ConfigureAwait(false)
        ?? throw AppException.NotFound();

    private async Task<(int Active, int Total)> ServiceCountsAsync(int categoryId, CancellationToken ct)
    {
        var list = await db.Set<Service>().AsNoTracking().Where(s => s.CategoryId == categoryId).Select(s => s.IsActive)
            .ToListAsync(ct).ConfigureAwait(false);
        return (list.Count(a => a), list.Count);
    }

    private async Task CheckCategoryNamesAsync(CategoryInput input, int? exceptId, CancellationToken ct)
    {
        var en = input.NameEn!.Trim();
        var ne = input.NameNe?.Trim();
        var clash = await db.Set<ServiceCategory>().AnyAsync(c => c.Id != exceptId
            && (c.NameEn == en || (ne != null && c.NameNe == ne)), ct).ConfigureAwait(false);
        if (clash)
        {
            throw new AppException(ErrorKind.Conflict, ErrorCodes.DuplicateName, "A category with this name already exists.");
        }
    }

    private async Task CheckServiceNamesAsync(ServiceInput input, int categoryId, int? exceptId, CancellationToken ct)
    {
        var en = input.NameEn!.Trim();
        var ne = input.NameNe?.Trim();
        var clash = await db.Set<Service>().AnyAsync(s => s.CategoryId == categoryId && s.Id != exceptId
            && (s.NameEn == en || (ne != null && s.NameNe == ne)), ct).ConfigureAwait(false);
        if (clash)
        {
            throw new AppException(ErrorKind.Conflict, ErrorCodes.DuplicateName, "This category already has a service with this name.");
        }
    }

    private static void Apply(ServiceCategory c, CategoryInput input)
    {
        c.NameEn = input.NameEn!.Trim();
        c.NameNe = Clean(input.NameNe);
        c.DescriptionEn = Clean(input.DescriptionEn);
        c.DescriptionNe = Clean(input.DescriptionNe);
    }

    private static void Apply(Service s, ServiceInput input)
    {
        s.NameEn = input.NameEn!.Trim();
        s.NameNe = Clean(input.NameNe);
        s.DescriptionEn = Clean(input.DescriptionEn);
        s.DescriptionNe = Clean(input.DescriptionNe);
        s.WhatsIncludedEn = Clean(input.WhatsIncludedEn);
        s.WhatsIncludedNe = Clean(input.WhatsIncludedNe);
        s.BookingMode = input.BookingMode!.Value;
        s.PriceBasis = input.PriceBasis;
        s.UnitNameEn = input.PriceBasis == PriceBasis.PerUnit ? Clean(input.UnitNameEn) : null;
        s.UnitNameNe = input.PriceBasis == PriceBasis.PerUnit ? Clean(input.UnitNameNe) : null;
        s.MinHours = input.PriceBasis == PriceBasis.PerHour ? input.MinHours : null;
        if (input.PriceBasis == PriceBasis.PerHour && s.MaxQuantity == 20)
        {
            s.MaxQuantity = 12; // default for per-hour services (FR-BKF-015)
        }
    }

    /// <summary>Strings are trimmed; empty becomes null (API_CONTRACT §5).</summary>
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static object Snapshot(ServiceCategory c) => new { c.NameEn, c.NameNe, c.DescriptionEn, c.DescriptionNe, c.IsActive, c.SortOrder };

    private static object Snapshot(Service s) => new
    {
        s.NameEn, s.NameNe, s.BookingMode, s.PriceBasis, s.UnitNameEn, s.MinHours, s.IsActive, s.SortOrder,
    };

    private static AdminCategory ToAdmin(ServiceCategory c, int active, int total, Guid? iconFileId) =>
        new(c.PublicId, c.NameEn, c.NameNe, c.DescriptionEn, c.DescriptionNe, iconFileId, c.SortOrder, c.IsActive, active, total,
            null, Concurrency.ETag(c.RowVersion));

    /// <summary>The icon upload to attach (the caller's own, purpose CategoryIcon), or null to have no icon.</summary>
    private async Task<StoredFile?> IconAsync(Guid? uploadId, long? currentFileId, CancellationToken ct) =>
        uploadId is { } id
            ? await files.ClaimUploadAsync(id, FilePurpose.CategoryIcon, currentUser.UserId ?? 0, currentFileId, "iconUploadId", ct)
                .ConfigureAwait(false)
            : null;

    private static AdminServiceDetail ToDetail(Service s, Guid categoryPublicId) =>
        new(s.PublicId, categoryPublicId, s.NameEn, s.NameNe, s.DescriptionEn, s.DescriptionNe, s.WhatsIncludedEn,
            s.WhatsIncludedNe, s.BookingMode, s.PriceBasis, s.UnitNameEn, s.UnitNameNe, s.MinHours, s.MinPrice, s.MaxPrice,
            s.VisitFee, s.InspectionFee, s.FeeDisclosureEn, s.FeeDisclosureNe, s.DefaultDurationMinutes, s.MaxQuantity,
            s.IsActive, BlockedBy(s), s.SortOrder, Concurrency.ETag(s.RowVersion));

    private static AppException Blocked(Dictionary<string, string[]> errors, string code, string message) =>
        new(ErrorKind.BusinessRule, code, message, errors);

    internal static AppException Validation(string field, string message) =>
        new(ErrorKind.BusinessRule, ErrorCodes.ValidationFailed, message,
            new Dictionary<string, string[]> { [field] = ["INVALID_FORMAT"] });
}
