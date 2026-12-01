using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Catalog.Contracts;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Catalog;

/// <summary>
/// Price ranges and fees of services, for pricing staff. Changes apply to new bookings only; bookings keep their own
/// copy. A narrower range marks providers' rates outside it OutOfRange: not bookable for that service until the
/// provider updates the rate.
/// </summary>
public sealed class PricingAdminService(IAppDbContext db, ICurrentUser currentUser, AuditTrail audit)
{
    private const string FeeNote = "Visit and inspection fee amounts depend on open decision OD-04b.";

    public async Task<PricingRuleList> RulesAsync(Guid? categoryId, CancellationToken ct)
    {
        var query = from service in db.Set<Service>().AsNoTracking()
                    join category in db.Set<ServiceCategory>().AsNoTracking() on service.CategoryId equals category.Id
                    join user in db.Set<User>().AsNoTracking() on service.UpdatedByUserId equals user.Id into changedBy
                    from user in changedBy.DefaultIfEmpty()
                    select new { service, category, ChangedByName = user == null ? null : user.FullName };
        if (categoryId is { } categoryPublicId)
        {
            query = query.Where(x => x.category.PublicId == categoryPublicId);
        }

        var rows = await query
            .OrderBy(x => x.category.SortOrder)
            .ThenBy(x => x.service.SortOrder)
            .ToListAsync(ct)
            .ConfigureAwait(false);
        var rateCounts = await db.Set<ProviderService>().AsNoTracking()
            .Where(rate => rate.IsActive && rate.Rate != null)
            .GroupBy(rate => rate.ServiceId)
            .Select(group => new
            {
                group.Key,
                WithRates = group.Count(),
                OutOfRange = group.Count(rate => rate.RateStatus == RateStatus.OutOfRange),
            })
            .ToDictionaryAsync(x => x.Key, ct)
            .ConfigureAwait(false);

        var items = rows.Select(x =>
        {
            var hasRates = rateCounts.TryGetValue(x.service.Id, out var counts);
            var lastChanged = x.service.UpdatedAt is { } at ? new ChangedBy(x.ChangedByName, at) : null;
            return new PricingRule(x.service.PublicId, x.service.NameEn, x.category.NameEn, x.service.BookingMode,
                x.service.PriceBasis, x.service.MinPrice, x.service.MaxPrice, x.service.VisitFee,
                x.service.InspectionFee, x.service.FeeDisclosureEn, x.service.FeeDisclosureNe,
                hasRates ? counts!.WithRates : 0, hasRates ? counts!.OutOfRange : 0, lastChanged,
                Concurrency.ETag(x.service.RowVersion));
        }).ToList();
        return new PricingRuleList(items, FeeNote);
    }

    /// <summary>Which providers' rates would fall outside the new range.</summary>
    public async Task<PricePreview> PreviewAsync(Guid serviceId, PricePreviewRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var service = await FindServiceAsync(serviceId, ct).ConfigureAwait(false);
        var affected = await AffectedProvidersAsync(service.Id, request.MinPrice, request.MaxPrice, ct)
            .ConfigureAwait(false);
        return new PricePreview(affected.Count, affected, ExistingBookingsKeepPrice: true);
    }

    public async Task<PricingUpdateResult> UpdateAsync(Guid serviceId, PricingUpdateRequest request, string? ifMatch,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var service = await FindServiceAsync(serviceId, ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, Concurrency.ETag(service.RowVersion));
        if (service.BookingMode != BookingMode.Quotation && request.MinPrice is null)
        {
            var errors = new Dictionary<string, string[]> { ["minPrice"] = ["REQUIRED"], ["maxPrice"] = ["REQUIRED"] };
            throw new AppException(ErrorKind.BusinessRule, ErrorCodes.ValidationFailed,
                "Fixed-price services need a price range.", errors);
        }

        // If provider rates changed since the preview, the admin must look again.
        var affected = await AffectedProvidersAsync(service.Id, request.MinPrice, request.MaxPrice, ct)
            .ConfigureAwait(false);
        if (request.ExpectedAffectedProviderCount != affected.Count)
        {
            throw new AppException(ErrorKind.Conflict, CatalogErrors.PreviewOutdated,
                    "The number of affected providers changed. Preview again.")
                .WithDetail("affectedProviderCount", affected.Count);
        }

        var before = new { service.MinPrice, service.MaxPrice, service.VisitFee, service.InspectionFee };
        ApplyPricing(service, request);
        audit.Add("pricing.update", "Service", service.PublicId.ToString(), currentUser.UserId,
            currentUser.Role ?? "Staff",
            after: new { service.MinPrice, service.MaxPrice, service.VisitFee, service.InspectionFee },
            note: request.Reason?.Text, before: before);
        var ratesMarked = await MarkRatesOutOfRangeAsync(service.Id, affected, ct).ConfigureAwait(false);
        await db.SaveChangesOrFailIfChangedAsync(ct).ConfigureAwait(false);

        return new PricingUpdateResult(service.PublicId, service.MinPrice, service.MaxPrice,
            RatesMadeInactive: ratesMarked, Concurrency.ETag(service.RowVersion));
    }

    /// <summary>
    /// Providers whose active rate for the service would fall outside the range (display names only).
    /// </summary>
    private Task<List<AffectedProvider>> AffectedProvidersAsync(int serviceId, decimal? min, decimal? max,
        CancellationToken ct) =>
        (from rate in db.Set<ProviderService>().AsNoTracking()
         join provider in db.Set<Provider>().AsNoTracking() on rate.ProviderId equals provider.Id
         where rate.ServiceId == serviceId
               && rate.IsActive
               && rate.Rate != null
               && rate.RateStatus == RateStatus.Active
               && min != null
               && (rate.Rate < min || rate.Rate > max)
         orderby provider.DisplayName
         select new AffectedProvider(provider.PublicId, provider.DisplayName, rate.Rate!.Value)).ToListAsync(ct);

    /// <summary>
    /// Rates outside the new range stop being bookable for this service until the provider updates them.
    /// Returns how many rates were marked.
    /// </summary>
    private async Task<int> MarkRatesOutOfRangeAsync(int serviceId, List<AffectedProvider> affected,
        CancellationToken ct)
    {
        var providerIds = affected.Select(x => x.ProviderPublicId).ToList();
        var rates = await (from rate in db.Set<ProviderService>()
                           join provider in db.Set<Provider>() on rate.ProviderId equals provider.Id
                           where rate.ServiceId == serviceId && providerIds.Contains(provider.PublicId)
                           select rate).ToListAsync(ct).ConfigureAwait(false);
        foreach (var rate in rates)
        {
            rate.RateStatus = RateStatus.OutOfRange;
        }

        return rates.Count;
    }

    private static void ApplyPricing(Service service, PricingUpdateRequest request)
    {
        service.MinPrice = request.MinPrice;
        service.MaxPrice = request.MaxPrice;
        service.VisitFee = request.VisitFee;
        service.InspectionFee = request.InspectionFee;
        service.FeeDisclosureEn = InputText.TrimOrNull(request.FeeDisclosureEn);
        service.FeeDisclosureNe = InputText.TrimOrNull(request.FeeDisclosureNe);
    }

    private async Task<Service> FindServiceAsync(Guid id, CancellationToken ct) =>
        await db.Set<Service>().FirstOrDefaultAsync(s => s.PublicId == id, ct).ConfigureAwait(false)
        ?? throw AppException.NotFound();
}
