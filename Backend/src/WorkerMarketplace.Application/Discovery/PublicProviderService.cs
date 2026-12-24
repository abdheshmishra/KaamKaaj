using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Discovery.Contracts;
using WorkerMarketplace.Application.Files;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Discovery;

/// <summary>
/// A provider's public profile, their next free times, and the provider's own preview of what customers see.
/// Only approved providers are shown; everything private stays out.
/// </summary>
public sealed class PublicProviderService(
    IAppDbContext db,
    IClock clock,
    FileService files,
    IOptions<DiscoveryOptions> options,
    ProviderBookability bookability,
    CurrentProviderLookup providers,
    BookingRequestChecks checks,
    EligibleProviderFinder finder,
    Operations.ProductEventRecorder events)
{
    private const int MaxRangeDays = 14;

    public async Task<PublicProviderProfile> GetAsync(Guid providerId, string language, CancellationToken ct)
    {
        var provider = await FindApprovedAsync(providerId, ct).ConfigureAwait(false);
        var check = await bookability.CheckAsync(provider, ct).ConfigureAwait(false);
        var profile = await ProfileOfAsync(provider, check.IsBookable, language, ct).ConfigureAwait(false);
        await events.RecordAsync("provider-viewed", new { providerId, bookable = check.IsBookable }, ct).ConfigureAwait(false);
        return profile;
    }

    /// <summary>
    /// The caller's own profile exactly as customers see it, even while they can't be booked, plus whether they
    /// appear in search at all and why they can't be booked.
    /// </summary>
    public async Task<PublicProviderProfile> PreviewMineAsync(string language, CancellationToken ct)
    {
        var provider = await providers.FindMyProviderAsync(ct).ConfigureAwait(false);
        var check = await bookability.CheckAsync(provider, ct).ConfigureAwait(false);
        var ownerActive = await db.Set<User>()
            .AnyAsync(u => u.Id == provider.OwnerUserId && u.Status == UserStatus.Active, ct).ConfigureAwait(false);
        var profile = await ProfileOfAsync(provider, check.IsBookable, language, ct).ConfigureAwait(false);
        return profile with
        {
            IsListed = provider.Status == ProviderStatus.Approved && ownerActive,
            Bookability = check,
        };
    }

    /// <summary>The provider's next free start times for a service in a ward (up to two weeks, at most 20).</summary>
    public async Task<ProviderFreeSlots> FreeSlotsAsync(Guid providerId, Guid serviceId, int wardId, DateOnly from,
        DateOnly to, int limit, int? quantity, CancellationToken ct)
    {
        var provider = await FindApprovedAsync(providerId, ct).ConfigureAwait(false);
        if (to < from)
        {
            throw ProviderErrors.Field("to", "END_BEFORE_START");
        }

        if (to.DayNumber - from.DayNumber + 1 > MaxRangeDays)
        {
            throw ProviderErrors.Field("to", "RANGE_TOO_LONG");
        }

        await checks.EnsureWardEnabledAsync(wardId, ct).ConfigureAwait(false);
        var service = await checks.FixedPriceServiceAsync(serviceId, ct).ConfigureAwait(false);
        var length = SlotGrid.LengthFor(service, checks.CheckQuantity(service, quantity));
        var calendar = (await finder.FindForBrowsingAsync(service, wardId, from, to, provider.Id, ct).ConfigureAwait(false))
            .SingleOrDefault();
        if (calendar is null)
        {
            return new ProviderFreeSlots([]);
        }

        var now = clock.UtcNow.UtcDateTime;
        var free = new List<FreeSlot>();
        for (var date = from; date <= to && free.Count < limit; date = date.AddDays(1))
        {
            free.AddRange(SlotGrid.SlotsOn(date, length)
                .Where(slot => slot.StartUtc > now && calendar.IsFreeAt(slot))
                .Take(limit - free.Count)
                .Select(slot => new FreeSlot(slot.StartUtc, slot.EndUtc)));
        }

        return new ProviderFreeSlots(free);
    }

    private async Task<Provider> FindApprovedAsync(Guid providerId, CancellationToken ct) =>
        await db.Set<Provider>().AsNoTracking()
            .FirstOrDefaultAsync(p => p.PublicId == providerId && p.Status == ProviderStatus.Approved, ct)
            .ConfigureAwait(false)
        ?? throw AppException.NotFound();

    private async Task<PublicProviderProfile> ProfileOfAsync(Provider provider, bool isBookable, string language,
        CancellationToken ct)
    {
        var photo = await db.FindCleanFileAsync(provider.ProfilePhotoFileId, ct).ConfigureAwait(false);
        var badges = await BadgesAsync(provider.Id, language, ct).ConfigureAwait(false);
        var services = await ServicesAsync(provider.Id, language, ct).ConfigureAwait(false);
        var areas = await AreasAsync(provider.Id, language, ct).ConfigureAwait(false);
        var isNew = provider.RatingCount < options.Value.NewProviderReviewThreshold;

        return new PublicProviderProfile(provider.PublicId, provider.Type, provider.DisplayName,
            photo is null ? null : files.Link(photo), LocalText.Pick(language, provider.BioEn, provider.BioNe),
            provider.MemberSince, isBookable, badges, isNew ? null : provider.RatingAverage, provider.RatingCount,
            isNew, provider.CompletedJobCount, services, areas);
    }

    private async Task<List<PublicBadge>> BadgesAsync(long providerId, string language, CancellationToken ct)
    {
        var rows = await (from badge in db.Set<ProviderBadge>().AsNoTracking()
                          join category in db.Set<ServiceCategory>().AsNoTracking()
                              on badge.CategoryId equals category.Id into categories
                          from category in categories.DefaultIfEmpty()
                          where badge.ProviderId == providerId && badge.RevokedAt == null
                          orderby badge.Id
                          select new { badge.PublicId, badge.Badge, Category = category })
            .ToListAsync(ct).ConfigureAwait(false);
        return rows.Select(row => new PublicBadge(row.PublicId, row.Badge, row.Category?.PublicId,
                row.Category is null ? null : LocalText.Pick(language, row.Category.NameEn, row.Category.NameNe)))
            .ToList();
    }

    /// <summary>Services that can be booked now: open service and category, and a rate inside the range (if priced).</summary>
    private async Task<List<PublicService>> ServicesAsync(long providerId, string language, CancellationToken ct)
    {
        var rows = await (from offered in db.Set<ProviderService>().AsNoTracking()
                          join service in db.Set<Service>().AsNoTracking() on offered.ServiceId equals service.Id
                          join category in db.Set<ServiceCategory>().AsNoTracking()
                              on service.CategoryId equals category.Id
                          where offered.ProviderId == providerId
                                && offered.IsActive
                                && offered.RateStatus == RateStatus.Active
                                && service.IsActive
                                && category.IsActive
                          orderby category.SortOrder, service.SortOrder
                          select new { offered.Rate, Service = service, Category = category })
            .ToListAsync(ct).ConfigureAwait(false);
        return rows
            .Where(row => row.Rate is not null || row.Service.BookingMode == BookingMode.Quotation)
            .Select(row => new PublicService(row.Service.PublicId,
                LocalText.Pick(language, row.Service.NameEn, row.Service.NameNe)!,
                LocalText.Pick(language, row.Category.NameEn, row.Category.NameNe)!,
                row.Service.BookingMode, row.Service.PriceBasis, row.Rate,
                LocalText.Pick(language, row.Service.UnitNameEn, row.Service.UnitNameNe), row.Service.MinHours))
            .ToList();
    }

    /// <summary>Enabled wards the provider covers, grouped by municipality.</summary>
    private async Task<List<PublicArea>> AreasAsync(long providerId, string language, CancellationToken ct)
    {
        var rows = await (from area in db.Set<ProviderServiceArea>().AsNoTracking()
                          join ward in db.Set<Ward>().AsNoTracking() on area.WardId equals ward.Id
                          join municipality in db.Set<Municipality>().AsNoTracking()
                              on ward.MunicipalityId equals municipality.Id
                          where area.ProviderId == providerId && area.IsActive && ward.IsEnabled
                          select new { Municipality = municipality, ward.WardNo })
            .ToListAsync(ct).ConfigureAwait(false);
        return rows
            .GroupBy(row => row.Municipality.Id)
            .Select(group => new PublicArea(group.Key,
                LocalText.Pick(language, group.First().Municipality.NameEn, group.First().Municipality.NameNe)!,
                group.Select(row => (int)row.WardNo).Order().ToList()))
            .OrderBy(area => area.MunicipalityName, StringComparer.Ordinal)
            .ToList();
    }
}
