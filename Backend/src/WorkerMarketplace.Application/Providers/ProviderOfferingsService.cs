using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Providers.Contracts;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

/// <summary>
/// What an approved provider offers and where: services, rates and service areas. Changes never alter existing
/// bookings. Every change also marks the provider row changed, so two devices editing at once conflict.
/// </summary>
public sealed class ProviderOfferingsService(IAppDbContext db, CurrentProviderLookup providers)
{
    public async Task<OfferedServices> GetServicesAsync(CancellationToken ct)
    {
        var provider = await providers.FindMyProviderAsync(ct).ConfigureAwait(false);
        return await ServicesOfAsync(provider, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Replaces the list of offered services. A newly added fixed-price service needs a rate inside its range.
    /// </summary>
    public async Task<OfferedServices> UpdateServicesAsync(ServicesUpdate input, string? ifMatch, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var provider = await providers.FindMyProviderAsync(ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, Concurrency.ETag(provider.RowVersion));
        var choices = input.Services!;
        var serviceIds = choices.Select(s => s.ServiceId!.Value).Distinct().ToList();
        var services = await OfferableService.LoadAsync(db, serviceIds, ct).ConfigureAwait(false);
        var rows = await db.Set<ProviderService>()
            .Where(s => s.ProviderId == provider.Id)
            .ToListAsync(ct).ConfigureAwait(false);
        CheckServiceChoices(choices, services, rows);

        // Removed services are hidden; existing bookings keep their own copy of the service.
        foreach (var row in rows)
        {
            row.IsActive = services.Any(s => s.Service.Id == row.ServiceId);
        }

        foreach (var choice in choices)
        {
            var service = services.First(s => s.Service.PublicId == choice.ServiceId).Service;
            OfferService(provider.Id, service, choice.Rate, rows);
        }

        await UpdateExperienceAsync(provider, input.ExperienceYears, ct).ConfigureAwait(false);
        db.MarkChanged(provider);
        await db.SaveOrReportConflictAsync(ct).ConfigureAwait(false);
        return await ServicesOfAsync(provider, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Changes only the listed rates. A rate brought back inside its range makes the service bookable again.
    /// </summary>
    public async Task<OfferedServices> UpdateRatesAsync(RatesInput input, string? ifMatch, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var provider = await providers.FindMyProviderAsync(ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, Concurrency.ETag(provider.RowVersion));
        var offered = await (from row in db.Set<ProviderService>()
                             join service in db.Set<Service>() on row.ServiceId equals service.Id
                             where row.ProviderId == provider.Id && row.IsActive
                             select new { Row = row, Service = service })
            .ToListAsync(ct).ConfigureAwait(false);

        var problems = new RateRangeProblems();
        for (var index = 0; index < input.Rates!.Count; index++)
        {
            var entry = input.Rates[index];
            var match = offered.FirstOrDefault(x => x.Service.PublicId == entry.ServiceId)
                        ?? throw ProviderErrors.Field($"rates[{index}].serviceId", "SERVICE_NOT_OFFERED",
                            "You don't offer this service.");
            if (!ServicePricing.IsFixedPrice(match.Service.BookingMode))
            {
                throw ProviderErrors.Field($"rates[{index}].serviceId", "SERVICE_NOT_FIXED_PRICE",
                    "This service is priced by quotation only.");
            }

            if (match.Service.MinPrice is null || ServicePricing.IsOutsideRange(entry.Rate, match.Service))
            {
                problems.Add($"rates[{index}].rate", match.Service);
                continue;
            }

            match.Row.Rate = entry.Rate;
            match.Row.RateStatus = RateStatus.Active;
        }

        problems.ThrowIfAny();
        db.MarkChanged(provider);
        await db.SaveOrReportConflictAsync(ct).ConfigureAwait(false);
        return await ServicesOfAsync(provider, ct).ConfigureAwait(false);
    }

    public async Task<ServiceAreas> GetAreasAsync(CancellationToken ct)
    {
        var provider = await providers.FindMyProviderAsync(ct).ConfigureAwait(false);
        return await AreasOfAsync(provider, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Replaces the service areas. Newly added wards must be enabled; wards already held may stay even if they were
    /// disabled since.
    /// </summary>
    public async Task<ServiceAreas> UpdateAreasAsync(AreasInput input, string? ifMatch, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var provider = await providers.FindMyProviderAsync(ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, Concurrency.ETag(provider.RowVersion));
        var wardIds = input.WardIds!.Distinct().ToList();
        var current = await ProviderSetupWriter.LoadAreasAsync(db, provider.Id, ct).ConfigureAwait(false);
        await CheckWardsAsync(wardIds, current, ct).ConfigureAwait(false);

        ProviderSetupWriter.ReplaceAreas(db, provider.Id, current, wardIds);
        db.MarkChanged(provider);
        await db.SaveOrReportConflictAsync(ct).ConfigureAwait(false);
        return await AreasOfAsync(provider, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Every chosen service must be open. A fixed-price service needs a rate (a newly offered one needs a new rate),
    /// and a rate that is sent must be inside the allowed range.
    /// </summary>
    private static void CheckServiceChoices(IReadOnlyList<ServiceChoice> choices, List<OfferableService> services,
        List<ProviderService> rows)
    {
        var problems = new RateRangeProblems();
        for (var index = 0; index < choices.Count; index++)
        {
            var choice = choices[index];
            var found = services.FirstOrDefault(s => s.Service.PublicId == choice.ServiceId);
            if (found is not { IsOpen: true })
            {
                throw ProviderErrors.Field($"services[{index}].serviceId", "SERVICE_INACTIVE",
                    "One of these services isn't available.");
            }

            var service = found.Service;
            if (!ServicePricing.IsFixedPrice(service.BookingMode))
            {
                continue;
            }

            var row = rows.FirstOrDefault(r => r.ServiceId == service.Id);
            var isNewlyOffered = row is null || !row.IsActive;
            var rate = choice.Rate ?? (isNewlyOffered ? null : row!.Rate);
            if (rate is null)
            {
                throw ProviderErrors.Field($"services[{index}].rate", "REQUIRED", "Set your rate for this service.");
            }

            if (choice.Rate is not null && ServicePricing.IsOutsideRange(rate, service))
            {
                problems.Add($"services[{index}].rate", service);
            }
        }

        problems.ThrowIfAny();
    }

    /// <summary>Makes the service offered (adding its row if needed) and sets the rate when one was sent.</summary>
    private void OfferService(long providerId, Service service, decimal? rate, List<ProviderService> rows)
    {
        var row = rows.FirstOrDefault(r => r.ServiceId == service.Id);
        if (row is null)
        {
            row = new ProviderService { ProviderId = providerId, ServiceId = service.Id };
            db.Set<ProviderService>().Add(row);
        }

        row.IsActive = true;
        if (rate is { } newRate && ServicePricing.IsFixedPrice(service.BookingMode))
        {
            row.Rate = newRate;
            row.RateStatus = RateStatus.Active;
        }
    }

    /// <summary>Experience years belong to an individual worker's profile.</summary>
    private async Task UpdateExperienceAsync(Provider provider, int? experienceYears, CancellationToken ct)
    {
        if (provider.Type != ProviderType.Individual || experienceYears is not { } years)
        {
            return;
        }

        var worker = await db.Set<WorkerProfile>()
            .FirstOrDefaultAsync(w => w.UserId == provider.OwnerUserId, ct).ConfigureAwait(false);
        if (worker is not null)
        {
            worker.ExperienceYears = (byte)years;
        }
    }

    private async Task CheckWardsAsync(List<int> wardIds, List<ProviderServiceArea> current, CancellationToken ct)
    {
        var wards = await db.Set<Ward>().AsNoTracking()
            .Where(w => wardIds.Contains(w.Id))
            .ToListAsync(ct).ConfigureAwait(false);
        for (var index = 0; index < wardIds.Count; index++)
        {
            var wardId = wardIds[index];
            var ward = wards.FirstOrDefault(w => w.Id == wardId);
            var isHeld = current.Any(c => c.WardId == wardId && c.IsActive);
            if (ward is null || (!ward.IsEnabled && !isHeld))
            {
                throw ProviderErrors.Field($"wardIds[{index}]", ward is null ? "AREA_UNKNOWN" : "AREA_NOT_ENABLED",
                    "One of these areas isn't available.");
            }
        }
    }

    private async Task<OfferedServices> ServicesOfAsync(Provider provider, CancellationToken ct)
    {
        var rows = await (from offered in db.Set<ProviderService>().AsNoTracking()
                          join service in db.Set<Service>().AsNoTracking() on offered.ServiceId equals service.Id
                          join category in db.Set<ServiceCategory>().AsNoTracking() on service.CategoryId equals category.Id
                          join rule in db.Set<CommissionRule>().AsNoTracking().Where(r => r.EffectiveTo == null)
                              on category.Id equals rule.CategoryId into rules
                          from rule in rules.DefaultIfEmpty()
                          where offered.ProviderId == provider.Id && offered.IsActive
                          orderby category.SortOrder, service.SortOrder
                          select new
                          {
                              Offered = offered,
                              Service = service,
                              Category = category,
                              Commission = rule == null ? (decimal?)null : rule.CommissionPercent,
                          })
            .ToListAsync(ct).ConfigureAwait(false);
        var experienceYears = provider.Type == ProviderType.Individual
            ? await db.Set<WorkerProfile>()
                .Where(w => w.UserId == provider.OwnerUserId)
                .Select(w => (int?)w.ExperienceYears)
                .FirstOrDefaultAsync(ct).ConfigureAwait(false)
            : null;

        var items = rows
            .Select(x => new OfferedService(x.Service.PublicId, x.Service.NameEn,
                new CategoryWithCommission(x.Category.PublicId, x.Category.NameEn, x.Commission), x.Service.BookingMode,
                x.Service.PriceBasis, x.Service.UnitNameEn, x.Service.MinHours, x.Service.MinPrice, x.Service.MaxPrice,
                x.Service.VisitFee, x.Service.FeeDisclosureEn, x.Offered.Rate, x.Offered.RateStatus, x.Offered.IsActive))
            .ToList();
        return new OfferedServices(experienceYears, items) { Etag = Concurrency.ETag(provider.RowVersion) };
    }

    private async Task<ServiceAreas> AreasOfAsync(Provider provider, CancellationToken ct)
    {
        var rows = await (from area in db.Set<ProviderServiceArea>().AsNoTracking()
                          join ward in db.Set<Ward>().AsNoTracking() on area.WardId equals ward.Id
                          join municipality in db.Set<Municipality>().AsNoTracking()
                              on ward.MunicipalityId equals municipality.Id
                          where area.ProviderId == provider.Id && area.IsActive
                          select new
                          {
                              MunicipalityId = municipality.Id,
                              MunicipalityName = municipality.NameEn,
                              Ward = ward,
                          })
            .ToListAsync(ct).ConfigureAwait(false);
        var items = rows
            .GroupBy(x => (x.MunicipalityId, x.MunicipalityName))
            .OrderBy(g => g.Key.MunicipalityName)
            .Select(g => new MunicipalityAreas(g.Key.MunicipalityId, g.Key.MunicipalityName, g
                .OrderBy(x => x.Ward.WardNo)
                .Select(x => new WardItem(x.Ward.Id, x.Ward.WardNo, x.Ward.IsEnabled))
                .ToList()))
            .ToList();
        return new ServiceAreas(items) { Etag = Concurrency.ETag(provider.RowVersion) };
    }
}
