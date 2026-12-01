using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Catalog.Contracts;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Application.Catalog;

/// <summary>
/// Admin editing of services. New services start inactive. Activation needs a Nepali name and, for fixed-price
/// services, a price range. Every change is audited; edits need the current ETag (If-Match).
/// </summary>
public sealed class ServiceAdminService(IAppDbContext db, ICurrentUser currentUser, AuditTrail audit)
{
    private const string EntityType = "Service";

    // Per-hour services are booked in hours, so they get a lower default maximum quantity.
    private const short DefaultMaxQuantity = 20;
    private const short DefaultPerHourMaxQuantity = 12;

    private string Actor => currentUser.Role ?? "Staff";

    /// <summary>Services in category and display order, optionally filtered.</summary>
    public async Task<AdminServiceList> ServicesAsync(Guid? categoryId, bool? active, string? name,
        CancellationToken ct)
    {
        var query = from service in db.Set<Service>().AsNoTracking()
                    join category in db.Set<ServiceCategory>().AsNoTracking() on service.CategoryId equals category.Id
                    select new { service, category };
        if (categoryId is { } categoryPublicId)
        {
            query = query.Where(x => x.category.PublicId == categoryPublicId);
        }

        if (active is { } isActive)
        {
            query = query.Where(x => x.service.IsActive == isActive);
        }

        if (!string.IsNullOrWhiteSpace(name))
        {
            var text = name.Trim();
            query = query.Where(x => x.service.NameEn.Contains(text)
                                     || (x.service.NameNe != null && x.service.NameNe.Contains(text)));
        }

        var rows = await query
            .OrderBy(x => x.category.SortOrder)
            .ThenBy(x => x.service.SortOrder)
            .ToListAsync(ct)
            .ConfigureAwait(false);
        var items = rows.Select(x => ToListItem(x.service, x.category.PublicId)).ToList();
        return new AdminServiceList(items);
    }

    public async Task<AdminServiceDetail> ServiceAsync(Guid id, CancellationToken ct)
    {
        var service = await FindServiceAsync(id, ct).ConfigureAwait(false);
        var categoryPublicId = await db.Set<ServiceCategory>()
            .Where(c => c.Id == service.CategoryId)
            .Select(c => c.PublicId)
            .SingleAsync(ct)
            .ConfigureAwait(false);
        return ToDetail(service, categoryPublicId);
    }

    public async Task<AdminServiceDetail> CreateServiceAsync(ServiceInput input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var category = await FindCategoryForInputAsync(input.CategoryId!.Value, ct).ConfigureAwait(false);
        await CheckNamesAreFreeAsync(input, category.Id, exceptId: null, ct).ConfigureAwait(false);
        var service = new Service
        {
            CategoryId = category.Id,
            SortOrder = await NextSortOrderAsync(category.Id, ct).ConfigureAwait(false),
            IsActive = false,
        };
        ApplyInput(service, input);
        db.Set<Service>().Add(service);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        audit.Add("catalog.service.create", EntityType, service.PublicId.ToString(), currentUser.UserId, Actor,
            after: Snapshot(service));
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return ToDetail(service, category.PublicId);
    }

    public async Task<AdminServiceDetail> UpdateServiceAsync(Guid id, ServiceInput input, string? ifMatch,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var service = await FindServiceAsync(id, ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, Concurrency.ETag(service.RowVersion));
        var category = await FindCategoryForInputAsync(input.CategoryId!.Value, ct).ConfigureAwait(false);
        await CheckNamesAreFreeAsync(input, category.Id, service.Id, ct).ConfigureAwait(false);
        if (service.IsActive && string.IsNullOrWhiteSpace(input.NameNe))
        {
            throw CatalogErrors.NepaliNameNeeded(CatalogErrors.NepaliNameRequired,
                "An active service needs a Nepali name.");
        }

        var before = Snapshot(service);
        if (service.CategoryId != category.Id)
        {
            // Moved to another category: it goes to the end of that category's list.
            service.CategoryId = category.Id;
            service.SortOrder = await NextSortOrderAsync(category.Id, ct).ConfigureAwait(false);
        }

        ApplyInput(service, input);
        var blocked = ServiceActivation.BlockedBy(service);
        if (service.IsActive && blocked.Count > 0)
        {
            throw CatalogErrors.Blocked(ServiceActivation.AsFieldErrors(blocked, "priceBasis"),
                ErrorCodes.ActivationBlocked, "This change would leave an active service incomplete.");
        }

        audit.Add("catalog.service.update", EntityType, service.PublicId.ToString(), currentUser.UserId, Actor,
            after: Snapshot(service), before: before);
        await db.SaveChangesOrFailIfChangedAsync(ct).ConfigureAwait(false);
        return ToDetail(service, category.PublicId);
    }

    public async Task<AdminServiceList> ReorderServicesAsync(Guid categoryId, IReadOnlyList<Guid> orderedIds,
        string? ifMatch, CancellationToken ct)
    {
        var category = await FindCategoryForInputAsync(categoryId, ct).ConfigureAwait(false);
        var services = await db.Set<Service>()
            .Where(s => s.CategoryId == category.Id)
            .ToListAsync(ct)
            .ConfigureAwait(false);
        Concurrency.Require(ifMatch, Concurrency.ListETag(services.Select(s => ((long)s.Id, s.RowVersion))));
        var existingIds = services.Select(s => s.PublicId).ToList();
        if (!CatalogOrdering.NamesEachItemOnce(orderedIds, existingIds))
        {
            throw CatalogErrors.Validation("orderedIds", "List exactly the services of this category, each once.");
        }

        for (var position = 0; position < orderedIds.Count; position++)
        {
            services.Single(s => s.PublicId == orderedIds[position]).SortOrder = position + 1;
        }

        audit.Add("catalog.service.reorder", "ServiceCategory", category.PublicId.ToString(), currentUser.UserId,
            Actor, after: new { orderedIds });
        await db.SaveChangesOrFailIfChangedAsync(ct).ConfigureAwait(false);
        return await ServicesAsync(categoryId, null, null, ct).ConfigureAwait(false);
    }

    /// <summary>The ETag a reorder of this category's services must send.</summary>
    public async Task<string> ServicesListETagAsync(Guid categoryId, CancellationToken ct)
    {
        var category = await FindCategoryForInputAsync(categoryId, ct).ConfigureAwait(false);
        var versions = await db.Set<Service>().AsNoTracking()
            .Where(s => s.CategoryId == category.Id)
            .Select(s => new { s.Id, s.RowVersion })
            .ToListAsync(ct)
            .ConfigureAwait(false);
        return Concurrency.ListETag(versions.Select(s => ((long)s.Id, s.RowVersion)));
    }

    public async Task<StateResult> SetServiceActiveAsync(Guid id, bool activate, ReasonBlock reason, string? ifMatch,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(reason);
        var service = await FindServiceAsync(id, ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, Concurrency.ETag(service.RowVersion));
        if (service.IsActive == activate)
        {
            var message = activate ? "This service is already active." : "This service is already inactive.";
            throw new AppException(ErrorKind.Conflict, ErrorCodes.AlreadyInState, message);
        }

        if (activate)
        {
            await CheckCanActivateAsync(service, ct).ConfigureAwait(false);
        }

        service.IsActive = activate;
        var action = activate ? "catalog.service.activate" : "catalog.service.deactivate";
        audit.Add(action, EntityType, service.PublicId.ToString(), currentUser.UserId, Actor,
            after: new { isActive = activate }, note: reason.Text);
        await db.SaveChangesOrFailIfChangedAsync(ct).ConfigureAwait(false);

        if (activate)
        {
            return new StateResult(true);
        }

        return new StateResult(false)
        {
            ActiveBookingsContinuing = 0,
            BookingsDrillDown = new DrillDown("bookings", $"serviceId={service.PublicId}&active=true"),
        };
    }

    /// <summary>The service must be complete and its category already active.</summary>
    private async Task CheckCanActivateAsync(Service service, CancellationToken ct)
    {
        var blocked = ServiceActivation.BlockedBy(service);
        if (blocked.Count > 0)
        {
            throw CatalogErrors.Blocked(ServiceActivation.AsFieldErrors(blocked, "minPrice"),
                ErrorCodes.ActivationBlocked, "Complete the service before activating it.");
        }

        var categoryActive = await db.Set<ServiceCategory>()
            .Where(c => c.Id == service.CategoryId)
            .Select(c => c.IsActive)
            .SingleAsync(ct)
            .ConfigureAwait(false);
        if (!categoryActive)
        {
            throw new AppException(ErrorKind.Conflict, CatalogErrors.CategoryInactive, "Activate the category first.");
        }
    }

    /// <summary>A category named in the request body; an unknown one is a validation error, not 404.</summary>
    private async Task<ServiceCategory> FindCategoryForInputAsync(Guid id, CancellationToken ct) =>
        await db.Set<ServiceCategory>().FirstOrDefaultAsync(c => c.PublicId == id, ct).ConfigureAwait(false)
        ?? throw CatalogErrors.UnknownCategory();

    private async Task<Service> FindServiceAsync(Guid id, CancellationToken ct) =>
        await db.Set<Service>().FirstOrDefaultAsync(s => s.PublicId == id, ct).ConfigureAwait(false)
        ?? throw AppException.NotFound();

    private async Task<int> NextSortOrderAsync(int categoryId, CancellationToken ct)
    {
        var lastOrder = await db.Set<Service>()
            .Where(s => s.CategoryId == categoryId)
            .MaxAsync(s => (int?)s.SortOrder, ct)
            .ConfigureAwait(false);
        return (lastOrder ?? 0) + 1;
    }

    /// <summary>No two services in a category may share an English or a Nepali name.</summary>
    private async Task CheckNamesAreFreeAsync(ServiceInput input, int categoryId, int? exceptId, CancellationToken ct)
    {
        var nameEn = input.NameEn!.Trim();
        var nameNe = input.NameNe?.Trim();
        var clash = await db.Set<Service>()
            .AnyAsync(s => s.CategoryId == categoryId
                           && s.Id != exceptId
                           && (s.NameEn == nameEn || (nameNe != null && s.NameNe == nameNe)), ct)
            .ConfigureAwait(false);
        if (clash)
        {
            throw new AppException(ErrorKind.Conflict, ErrorCodes.DuplicateName,
                "This category already has a service with this name.");
        }
    }

    private static void ApplyInput(Service service, ServiceInput input)
    {
        var priceBasis = input.PriceBasis;
        service.NameEn = input.NameEn!.Trim();
        service.NameNe = InputText.TrimOrNull(input.NameNe);
        service.DescriptionEn = InputText.TrimOrNull(input.DescriptionEn);
        service.DescriptionNe = InputText.TrimOrNull(input.DescriptionNe);
        service.WhatsIncludedEn = InputText.TrimOrNull(input.WhatsIncludedEn);
        service.WhatsIncludedNe = InputText.TrimOrNull(input.WhatsIncludedNe);
        service.BookingMode = input.BookingMode!.Value;
        service.PriceBasis = priceBasis;
        service.UnitNameEn = priceBasis == PriceBasis.PerUnit ? InputText.TrimOrNull(input.UnitNameEn) : null;
        service.UnitNameNe = priceBasis == PriceBasis.PerUnit ? InputText.TrimOrNull(input.UnitNameNe) : null;
        service.MinHours = priceBasis == PriceBasis.PerHour ? input.MinHours : null;
        if (priceBasis == PriceBasis.PerHour && service.MaxQuantity == DefaultMaxQuantity)
        {
            service.MaxQuantity = DefaultPerHourMaxQuantity;
        }
    }

    private static object Snapshot(Service service) => new
    {
        service.NameEn,
        service.NameNe,
        service.BookingMode,
        service.PriceBasis,
        service.UnitNameEn,
        service.MinHours,
        service.IsActive,
        service.SortOrder,
    };

    private static AdminServiceItem ToListItem(Service service, Guid categoryPublicId) =>
        new(service.PublicId, categoryPublicId, service.NameEn, service.NameNe, service.BookingMode,
            service.PriceBasis, service.MinPrice, service.MaxPrice, service.VisitFee, service.IsActive,
            ServiceActivation.BlockedBy(service), service.SortOrder, Concurrency.ETag(service.RowVersion));

    private static AdminServiceDetail ToDetail(Service service, Guid categoryPublicId) =>
        new(service.PublicId, categoryPublicId, service.NameEn, service.NameNe, service.DescriptionEn,
            service.DescriptionNe, service.WhatsIncludedEn, service.WhatsIncludedNe, service.BookingMode,
            service.PriceBasis, service.UnitNameEn, service.UnitNameNe, service.MinHours, service.MinPrice,
            service.MaxPrice, service.VisitFee, service.InspectionFee, service.FeeDisclosureEn, service.FeeDisclosureNe,
            service.DefaultDurationMinutes, service.MaxQuantity, service.IsActive, ServiceActivation.BlockedBy(service),
            service.SortOrder, Concurrency.ETag(service.RowVersion));
}
