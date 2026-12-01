using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

public sealed partial class ProviderSettings
{
    // ---------- services and rates ----------

    public async Task<OfferedServices> ServicesAsync(CancellationToken ct) =>
        await ServicesOfAsync(await MyProviderAsync(ct).ConfigureAwait(false), ct).ConfigureAwait(false);

    /// <summary>The full list of offered services. A newly added fixed-price service needs a rate inside the range.</summary>
    public async Task<OfferedServices> UpdateServicesAsync(ServicesUpdate input, string? ifMatch, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var provider = await MyProviderAsync(ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, Concurrency.ETag(provider.RowVersion));
        var ids = input.Services!.Select(s => s.ServiceId!.Value).Distinct().ToList();
        var services = await (from s in db.Set<Service>()
                              join c in db.Set<ServiceCategory>() on s.CategoryId equals c.Id
                              where ids.Contains(s.PublicId)
                              select new { s, CategoryActive = c.IsActive }).ToListAsync(ct).ConfigureAwait(false);
        var rows = await db.Set<ProviderService>().Where(x => x.ProviderId == provider.Id).ToListAsync(ct).ConfigureAwait(false);

        var outOfRange = new Dictionary<string, string[]>();
        var allowed = new List<object>();
        for (var i = 0; i < input.Services!.Count; i++)
        {
            var choice = input.Services[i];
            var found = services.FirstOrDefault(x => x.s.PublicId == choice.ServiceId);
            if (found is not { s.IsActive: true, CategoryActive: true })
            {
                throw Field($"services[{i}].serviceId", "SERVICE_INACTIVE", "One of these services isn't available.");
            }

            var service = found.s;
            var row = rows.FirstOrDefault(r => r.ServiceId == service.Id);
            var newlyOffered = row is null || !row.IsActive;
            if (ProviderApplications.IsFixedPrice(service.BookingMode))
            {
                var rate = choice.Rate ?? (newlyOffered ? null : row!.Rate);
                if (rate is null)
                {
                    throw Field($"services[{i}].rate", "REQUIRED", "Set your rate for this service.");
                }

                if (choice.Rate is not null && (rate < service.MinPrice || rate > service.MaxPrice))
                {
                    outOfRange[$"services[{i}].rate"] = [ProviderApplications.RateOutOfRange];
                    allowed.Add(new { serviceId = service.PublicId, minPrice = service.MinPrice, maxPrice = service.MaxPrice });
                }
            }
        }

        if (outOfRange.Count > 0)
        {
            throw new AppException(ErrorKind.BusinessRule, ProviderApplications.RateOutOfRange, "A rate is outside the allowed range.", outOfRange)
                .WithDetail("allowedRanges", allowed);
        }

        foreach (var row in rows)
        {
            row.IsActive = services.Any(x => x.s.Id == row.ServiceId); // removed services are hidden; bookings keep their copy
        }

        foreach (var choice in input.Services!)
        {
            var service = services.First(x => x.s.PublicId == choice.ServiceId).s;
            var row = rows.FirstOrDefault(r => r.ServiceId == service.Id);
            if (row is null)
            {
                row = new ProviderService { ProviderId = provider.Id, ServiceId = service.Id };
                db.Set<ProviderService>().Add(row);
            }

            row.IsActive = true;
            if (choice.Rate is { } rate && ProviderApplications.IsFixedPrice(service.BookingMode))
            {
                row.Rate = rate;
                row.RateStatus = RateStatus.Active;
            }
        }

        if (provider.Type == ProviderType.Individual && input.ExperienceYears is { } years
            && await db.Set<WorkerProfile>().FirstOrDefaultAsync(w => w.UserId == provider.OwnerUserId, ct).ConfigureAwait(false) is { } worker)
        {
            worker.ExperienceYears = (byte)years;
        }

        Touch(provider);
        await SaveAsync(ct).ConfigureAwait(false);
        return await ServicesOfAsync(provider, ct).ConfigureAwait(false);
    }

    /// <summary>Changes only the listed rates; a rate brought back inside the range makes the service bookable again.</summary>
    public async Task<OfferedServices> UpdateRatesAsync(RatesInput input, string? ifMatch, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var provider = await MyProviderAsync(ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, Concurrency.ETag(provider.RowVersion));
        var offered = await (from ps in db.Set<ProviderService>()
                             join s in db.Set<Service>() on ps.ServiceId equals s.Id
                             where ps.ProviderId == provider.Id && ps.IsActive
                             select new { ps, s }).ToListAsync(ct).ConfigureAwait(false);

        var outOfRange = new Dictionary<string, string[]>();
        var allowed = new List<object>();
        for (var i = 0; i < input.Rates!.Count; i++)
        {
            var entry = input.Rates[i];
            var match = offered.FirstOrDefault(x => x.s.PublicId == entry.ServiceId)
                        ?? throw Field($"rates[{i}].serviceId", "SERVICE_NOT_OFFERED", "You don't offer this service.");
            if (!ProviderApplications.IsFixedPrice(match.s.BookingMode))
            {
                throw Field($"rates[{i}].serviceId", "SERVICE_NOT_FIXED_PRICE", "This service is priced by quotation only.");
            }

            if (match.s.MinPrice is null || entry.Rate < match.s.MinPrice || entry.Rate > match.s.MaxPrice)
            {
                outOfRange[$"rates[{i}].rate"] = [ProviderApplications.RateOutOfRange];
                allowed.Add(new { serviceId = match.s.PublicId, minPrice = match.s.MinPrice, maxPrice = match.s.MaxPrice });
                continue;
            }

            match.ps.Rate = entry.Rate;
            match.ps.RateStatus = RateStatus.Active;
        }

        if (outOfRange.Count > 0)
        {
            throw new AppException(ErrorKind.BusinessRule, ProviderApplications.RateOutOfRange, "A rate is outside the allowed range.", outOfRange)
                .WithDetail("allowedRanges", allowed);
        }

        Touch(provider);
        await SaveAsync(ct).ConfigureAwait(false);
        return await ServicesOfAsync(provider, ct).ConfigureAwait(false);
    }

    private async Task<OfferedServices> ServicesOfAsync(Provider provider, CancellationToken ct)
    {
        var rows = await (from ps in db.Set<ProviderService>().AsNoTracking()
                          join s in db.Set<Service>().AsNoTracking() on ps.ServiceId equals s.Id
                          join c in db.Set<ServiceCategory>().AsNoTracking() on s.CategoryId equals c.Id
                          join r in db.Set<CommissionRule>().AsNoTracking().Where(r => r.EffectiveToUtc == null) on c.Id equals r.CategoryId into rs
                          from r in rs.DefaultIfEmpty()
                          where ps.ProviderId == provider.Id && ps.IsActive
                          orderby c.SortOrder, s.SortOrder
                          select new { ps, s, c, Commission = r == null ? (decimal?)null : r.CommissionPercent }).ToListAsync(ct).ConfigureAwait(false);
        var years = provider.Type == ProviderType.Individual
            ? await db.Set<WorkerProfile>().Where(w => w.UserId == provider.OwnerUserId).Select(w => (int?)w.ExperienceYears).FirstOrDefaultAsync(ct).ConfigureAwait(false)
            : null;
        return new OfferedServices(years, rows.Select(x => new OfferedService(x.s.PublicId, x.s.NameEn,
            new CategoryWithCommission(x.c.PublicId, x.c.NameEn, x.Commission), x.s.BookingMode, x.s.PriceBasis, x.s.UnitNameEn, x.s.MinHours,
            x.s.MinPrice, x.s.MaxPrice, x.s.VisitFee, x.s.FeeDisclosureEn, x.ps.Rate, x.ps.RateStatus, x.ps.IsActive)).ToList())
        {
            Etag = Concurrency.ETag(provider.RowVersion),
        };
    }

    // ---------- areas ----------

    public async Task<ServiceAreas> AreasAsync(CancellationToken ct) =>
        await AreasOfAsync(await MyProviderAsync(ct).ConfigureAwait(false), ct).ConfigureAwait(false);

    /// <summary>Replace the areas. Newly added wards must be enabled; wards already held may stay even if disabled since.</summary>
    public async Task<ServiceAreas> UpdateAreasAsync(AreasInput input, string? ifMatch, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var provider = await MyProviderAsync(ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, Concurrency.ETag(provider.RowVersion));
        var ids = input.WardIds!.Distinct().ToList();
        var current = await db.Set<ProviderServiceArea>().Where(a => a.ProviderId == provider.Id).ToListAsync(ct).ConfigureAwait(false);
        var wards = await db.Set<Ward>().AsNoTracking().Where(w => ids.Contains(w.Id)).ToListAsync(ct).ConfigureAwait(false);
        for (var i = 0; i < ids.Count; i++)
        {
            var ward = wards.FirstOrDefault(w => w.Id == ids[i]);
            var held = current.Any(c => c.WardId == ids[i] && c.IsActive);
            if (ward is null || (!ward.IsEnabled && !held))
            {
                throw Field($"wardIds[{i}]", ward is null ? "AREA_UNKNOWN" : "AREA_NOT_ENABLED", "One of these areas isn't available.");
            }
        }

        foreach (var row in current)
        {
            row.IsActive = ids.Contains(row.WardId); // removed wards are hidden, not deleted (D-048)
        }

        foreach (var id in ids.Where(id => current.All(c => c.WardId != id)))
        {
            db.Set<ProviderServiceArea>().Add(new ProviderServiceArea { ProviderId = provider.Id, WardId = id });
        }

        Touch(provider);
        await SaveAsync(ct).ConfigureAwait(false);
        return await AreasOfAsync(provider, ct).ConfigureAwait(false);
    }

    private async Task<ServiceAreas> AreasOfAsync(Provider provider, CancellationToken ct)
    {
        var rows = await (from a in db.Set<ProviderServiceArea>().AsNoTracking()
                          join w in db.Set<Ward>().AsNoTracking() on a.WardId equals w.Id
                          join m in db.Set<Municipality>().AsNoTracking() on w.MunicipalityId equals m.Id
                          where a.ProviderId == provider.Id && a.IsActive
                          select new { m.Id, m.NameEn, w }).ToListAsync(ct).ConfigureAwait(false);
        return new ServiceAreas(rows.GroupBy(x => (x.Id, x.NameEn)).OrderBy(g => g.Key.NameEn)
            .Select(g => new MunicipalityAreas(g.Key.Id, g.Key.NameEn, g.OrderBy(x => x.w.WardNo)
                .Select(x => new WardItem(x.w.Id, x.w.WardNo, x.w.IsEnabled)).ToList())).ToList())
        {
            Etag = Concurrency.ETag(provider.RowVersion),
        };
    }

    // ---------- weekly hours ----------

    /// <summary>scope Provider: the provider's/company's hours. scope Self: a company member's own hours (falls back to company hours).</summary>
    public async Task<WeeklyAvailability> AvailabilityAsync(bool self, CancellationToken ct)
    {
        if (!self)
        {
            var provider = await MyProviderAsync(ct).ConfigureAwait(false);
            return await HoursOfAsync(provider, null, provider.RowVersion, ct).ConfigureAwait(false);
        }

        var (company, membership) = await MyWorkplaceAsync(ct).ConfigureAwait(false);
        return await HoursOfAsync(company, membership, membership?.RowVersion ?? company.RowVersion, ct).ConfigureAwait(false);
    }

    public async Task<WeeklyAvailability> UpdateAvailabilityAsync(bool self, AvailabilityUpdate input, string? ifMatch, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        Provider provider;
        CompanyMember? membership = null;
        if (self)
        {
            (provider, membership) = await MyWorkplaceAsync(ct).ConfigureAwait(false);
            Concurrency.Require(ifMatch, Concurrency.ETag(membership?.RowVersion ?? provider.RowVersion));
        }
        else
        {
            provider = await MyProviderAsync(ct).ConfigureAwait(false);
            Concurrency.Require(ifMatch, Concurrency.ETag(provider.RowVersion));
        }

        var memberUserId = membership?.UserId;
        var parsed = input.FollowCompanyHours == true && membership is not null
            ? new WeeklyHours.Parsed([], [])
            : WeeklyHours.Parse(input.Weekly!, allowEmptyWeek: true); // an empty week = no bookable slots

        foreach (var old in await db.Set<AvailabilityRule>()
                     .Where(r => r.ProviderId == provider.Id && r.MemberUserId == memberUserId && r.IsActive).ToListAsync(ct).ConfigureAwait(false))
        {
            old.IsActive = false; // kept as history (D-048); accepted jobs outside the new hours stay (FR-COM-014)
        }

        db.Set<AvailabilityRule>().AddRange(parsed.Ranges.Select(x => new AvailabilityRule
        {
            ProviderId = provider.Id, MemberUserId = memberUserId, DayOfWeek = x.Day, StartLocalTime = x.Start, EndLocalTime = x.End,
        }));
        if (membership is not null)
        {
            Touch(membership);
        }

        Touch(provider);
        await SaveAsync(ct).ConfigureAwait(false);
        return await HoursOfAsync(provider, membership, membership?.RowVersion ?? provider.RowVersion, ct).ConfigureAwait(false);
    }

    private async Task<WeeklyAvailability> HoursOfAsync(Provider provider, CompanyMember? membership, byte[] rowVersion, CancellationToken ct)
    {
        var memberUserId = membership?.UserId;
        var rules = await db.Set<AvailabilityRule>().AsNoTracking()
            .Where(r => r.ProviderId == provider.Id && r.MemberUserId == memberUserId && r.IsActive).ToListAsync(ct).ConfigureAwait(false);
        var follows = false;
        if (membership is not null && rules.Count == 0)
        {
            follows = true; // a member without own hours works the company's hours
            rules = await db.Set<AvailabilityRule>().AsNoTracking()
                .Where(r => r.ProviderId == provider.Id && r.MemberUserId == null && r.IsActive).ToListAsync(ct).ConfigureAwait(false);
        }

        return new WeeklyAvailability(membership is null ? "Provider" : "Self", follows, WeeklyHours.ToDays(rules)) { Etag = Concurrency.ETag(rowVersion) };
    }
}
