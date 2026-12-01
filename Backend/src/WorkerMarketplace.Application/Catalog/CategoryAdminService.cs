using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Catalog.Contracts;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Files;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Files;

namespace WorkerMarketplace.Application.Catalog;

/// <summary>
/// Admin editing of service categories. New categories start inactive, and an active category needs a Nepali name.
/// Every change is audited; edits need the current ETag (If-Match).
/// </summary>
public sealed class CategoryAdminService(
    IAppDbContext db,
    ICurrentUser currentUser,
    AuditTrail audit,
    FileService files)
{
    private const string EntityType = "ServiceCategory";

    private string Actor => currentUser.Role ?? "Staff";

    /// <summary>All categories in display order. The current commission is included only when asked for.</summary>
    public async Task<AdminCategoryList> CategoriesAsync(bool includeCommission, CancellationToken ct)
    {
        var categories = await db.Set<ServiceCategory>().AsNoTracking()
            .OrderBy(c => c.SortOrder)
            .ThenBy(c => c.Id)
            .ToListAsync(ct)
            .ConfigureAwait(false);
        var serviceCounts = await db.Set<Service>().AsNoTracking()
            .GroupBy(s => s.CategoryId)
            .Select(group => new { group.Key, Total = group.Count(), Active = group.Count(s => s.IsActive) })
            .ToDictionaryAsync(x => x.Key, ct)
            .ConfigureAwait(false);
        var commission = includeCommission
            ? await CurrentCommissionAsync(ct).ConfigureAwait(false)
            : [];
        var iconPublicIds = await IconPublicIdsAsync(categories, ct).ConfigureAwait(false);

        var items = categories.Select(category =>
        {
            var hasServices = serviceCounts.TryGetValue(category.Id, out var counts);
            Guid? iconId = category.IconFileId is { } fileId ? iconPublicIds.GetValueOrDefault(fileId) : null;
            return ToAdminCategory(category, hasServices ? counts!.Active : 0, hasServices ? counts!.Total : 0,
                iconId, commission.GetValueOrDefault(category.Id));
        }).ToList();
        return new AdminCategoryList(items, ListETag(categories));
    }

    public async Task<AdminCategory> CreateCategoryAsync(CategoryInput input, CancellationToken ct)
    {
        var categories = db.Set<ServiceCategory>();
        await CheckNamesAreFreeAsync(input, exceptId: null, ct).ConfigureAwait(false);
        var lastOrder = await categories.MaxAsync(c => (int?)c.SortOrder, ct).ConfigureAwait(false) ?? 0;
        var category = new ServiceCategory { SortOrder = lastOrder + 1, IsActive = false };
        ApplyInput(category, input);
        var icon = await ClaimIconAsync(input.IconUploadId, null, ct).ConfigureAwait(false);
        category.IconFileId = icon?.Id;
        categories.Add(category);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        audit.Add("catalog.category.create", EntityType, category.PublicId.ToString(), currentUser.UserId, Actor,
            after: Snapshot(category));
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        return ToAdminCategory(category, 0, 0, icon?.PublicId, null) with
        {
            Warnings = category.DescriptionNe is null ? ["NEPALI_DESCRIPTION_MISSING"] : null,
        };
    }

    public async Task<AdminCategory> UpdateCategoryAsync(Guid id, CategoryInput input, string? ifMatch,
        CancellationToken ct)
    {
        var category = await FindCategoryAsync(id, ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, Concurrency.ETag(category.RowVersion));
        await CheckNamesAreFreeAsync(input, category.Id, ct).ConfigureAwait(false);
        if (category.IsActive && string.IsNullOrWhiteSpace(input.NameNe))
        {
            throw CatalogErrors.NepaliNameNeeded(CatalogErrors.NepaliNameRequired,
                "An active category needs a Nepali name.");
        }

        var before = Snapshot(category);
        ApplyInput(category, input);
        var icon = await ClaimIconAsync(input.IconUploadId, category.IconFileId, ct).ConfigureAwait(false);
        category.IconFileId = icon?.Id;
        audit.Add("catalog.category.update", EntityType, category.PublicId.ToString(), currentUser.UserId, Actor,
            after: Snapshot(category), before: before);
        await db.SaveChangesOrFailIfChangedAsync(ct).ConfigureAwait(false);

        var (active, total) = await ServiceCountsAsync(category.Id, ct).ConfigureAwait(false);
        return ToAdminCategory(category, active, total, icon?.PublicId, null);
    }

    public async Task<AdminCategoryList> ReorderCategoriesAsync(IReadOnlyList<Guid> orderedIds, string? ifMatch,
        CancellationToken ct)
    {
        var categories = await db.Set<ServiceCategory>().ToListAsync(ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, ListETag(categories));
        var existingIds = categories.Select(c => c.PublicId).ToList();
        if (!CatalogOrdering.NamesEachItemOnce(orderedIds, existingIds))
        {
            throw CatalogErrors.Validation("orderedIds", "Every category must appear exactly once.");
        }

        for (var position = 0; position < orderedIds.Count; position++)
        {
            categories.Single(c => c.PublicId == orderedIds[position]).SortOrder = position + 1;
        }

        audit.Add("catalog.category.reorder", EntityType, "all", currentUser.UserId, Actor, after: new { orderedIds });
        await db.SaveChangesOrFailIfChangedAsync(ct).ConfigureAwait(false);
        return await CategoriesAsync(includeCommission: false, ct).ConfigureAwait(false);
    }

    public async Task<StateResult> SetCategoryActiveAsync(Guid id, bool activate, ReasonBlock reason, string? ifMatch,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(reason);
        var category = await FindCategoryAsync(id, ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, Concurrency.ETag(category.RowVersion));
        if (category.IsActive == activate)
        {
            var message = activate ? "This category is already active." : "This category is already inactive.";
            throw new AppException(ErrorKind.Conflict, ErrorCodes.AlreadyInState, message);
        }

        if (activate && string.IsNullOrWhiteSpace(category.NameNe))
        {
            throw CatalogErrors.NepaliNameNeeded(ErrorCodes.ActivationBlocked, "Add a Nepali name before activating.");
        }

        category.IsActive = activate;
        var action = activate ? "catalog.category.activate" : "catalog.category.deactivate";
        audit.Add(action, EntityType, category.PublicId.ToString(), currentUser.UserId, Actor,
            after: new { isActive = activate }, note: reason.Text);
        await db.SaveChangesOrFailIfChangedAsync(ct).ConfigureAwait(false);

        if (activate)
        {
            return new StateResult(true) { CategoryPublicId = category.PublicId };
        }

        // Existing bookings continue; there are none until the booking engine exists.
        return new StateResult(false)
        {
            CategoryPublicId = category.PublicId,
            ActiveBookingsContinuing = 0,
            BookingsDrillDown = new DrillDown("bookings", $"categoryId={category.PublicId}&active=true"),
        };
    }

    private static string ListETag(IEnumerable<ServiceCategory> categories) =>
        Concurrency.ListETag(categories.Select(c => ((long)c.Id, c.RowVersion)));

    private Task<Dictionary<int, decimal?>> CurrentCommissionAsync(CancellationToken ct) =>
        db.Set<CommissionRule>().AsNoTracking()
            .Where(rule => rule.EffectiveTo == null)
            .ToDictionaryAsync(rule => rule.CategoryId, rule => (decimal?)rule.CommissionPercent, ct);

    /// <summary>Public IDs of the categories' icon files, by internal file ID.</summary>
    private Task<Dictionary<long, Guid>> IconPublicIdsAsync(List<ServiceCategory> categories, CancellationToken ct)
    {
        var iconIds = categories
            .Where(c => c.IconFileId != null)
            .Select(c => c.IconFileId!.Value)
            .ToList();
        return db.Set<StoredFile>().AsNoTracking()
            .Where(file => iconIds.Contains(file.Id))
            .ToDictionaryAsync(file => file.Id, file => file.PublicId, ct);
    }

    private async Task<ServiceCategory> FindCategoryAsync(Guid id, CancellationToken ct) =>
        await db.Set<ServiceCategory>().FirstOrDefaultAsync(c => c.PublicId == id, ct).ConfigureAwait(false)
        ?? throw AppException.NotFound();

    private async Task<(int Active, int Total)> ServiceCountsAsync(int categoryId, CancellationToken ct)
    {
        var activeFlags = await db.Set<Service>().AsNoTracking()
            .Where(s => s.CategoryId == categoryId)
            .Select(s => s.IsActive)
            .ToListAsync(ct)
            .ConfigureAwait(false);
        return (activeFlags.Count(isActive => isActive), activeFlags.Count);
    }

    /// <summary>No two categories may share an English or a Nepali name.</summary>
    private async Task CheckNamesAreFreeAsync(CategoryInput input, int? exceptId, CancellationToken ct)
    {
        var nameEn = input.NameEn!.Trim();
        var nameNe = input.NameNe?.Trim();
        var clash = await db.Set<ServiceCategory>()
            .AnyAsync(c => c.Id != exceptId && (c.NameEn == nameEn || (nameNe != null && c.NameNe == nameNe)), ct)
            .ConfigureAwait(false);
        if (clash)
        {
            throw new AppException(ErrorKind.Conflict, ErrorCodes.DuplicateName,
                "A category with this name already exists.");
        }
    }

    /// <summary>The icon upload to attach (the caller's own, purpose CategoryIcon), or null to have no icon.</summary>
    private async Task<StoredFile?> ClaimIconAsync(Guid? uploadId, long? currentFileId, CancellationToken ct)
    {
        if (uploadId is not { } id)
        {
            return null;
        }

        return await files
            .ClaimUploadAsync(id, FilePurpose.CategoryIcon, currentUser.UserId ?? 0, currentFileId, "iconUploadId", ct)
            .ConfigureAwait(false);
    }

    private static void ApplyInput(ServiceCategory category, CategoryInput input)
    {
        category.NameEn = input.NameEn!.Trim();
        category.NameNe = InputText.TrimOrNull(input.NameNe);
        category.DescriptionEn = InputText.TrimOrNull(input.DescriptionEn);
        category.DescriptionNe = InputText.TrimOrNull(input.DescriptionNe);
    }

    private static object Snapshot(ServiceCategory category) => new
    {
        category.NameEn,
        category.NameNe,
        category.DescriptionEn,
        category.DescriptionNe,
        category.IsActive,
        category.SortOrder,
    };

    private static AdminCategory ToAdminCategory(ServiceCategory category, int activeServices, int totalServices,
        Guid? iconFileId, decimal? commissionPercent) =>
        new(category.PublicId, category.NameEn, category.NameNe, category.DescriptionEn, category.DescriptionNe,
            iconFileId, category.SortOrder, category.IsActive, activeServices, totalServices, commissionPercent,
            Concurrency.ETag(category.RowVersion));
}
