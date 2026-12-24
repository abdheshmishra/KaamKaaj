using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Discovery.Contracts;
using WorkerMarketplace.Application.Files;
using WorkerMarketplace.Application.Files.Contracts;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Files;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Discovery;

/// <summary>
/// Customer search: providers who can do a fixed-price service in a ward at a chosen time.
/// Recommended order: soonest free time, then rating (only once a provider has enough reviews), then completed jobs;
/// one of the top 5 places goes to a randomly chosen new provider so new people get a fair start.
/// Complaint counts are never used.
/// </summary>
public sealed class ProviderSearchService(
    IAppDbContext db,
    IClock clock,
    FileService files,
    IOptions<DiscoveryOptions> options,
    BookingRequestChecks checks,
    EligibleProviderFinder finder,
    Operations.ProductEventRecorder events)
{
    private const int TopPlaces = 5;

    public async Task<ProviderSearchResult> SearchAsync(ProviderSearchQuery query, string language,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        var service = await checks.FixedPriceServiceAsync(query.ServiceId, ct).ConfigureAwait(false);
        await checks.EnsureWardEnabledAsync(query.WardId, ct).ConfigureAwait(false);
        var quantity = checks.CheckQuantity(service, query.Quantity);
        var slot = CheckSlot(query);
        CheckPriceFilter(query);

        var today = NepalCalendar.Today(clock);
        var calendars = await finder.FindForBrowsingAsync(service, query.WardId, today,
            SlotGrid.NepalDateOf(slot.StartUtc), null, ct).ConfigureAwait(false);
        var badges = await BadgesAsync(calendars.Select(c => c.Provider.Id).ToList(), service.CategoryId, ct)
            .ConfigureAwait(false);
        var matches = calendars
            .Where(calendar => calendar.IsFreeAt(slot))
            .Select(calendar => ToMatch(calendar, badges, slot, SlotGrid.LengthFor(service, quantity)))
            .Where(match => PassesFilters(match, query))
            .ToList();

        var (offset, seed) = ReadCursor(query.Cursor);
        var ordered = Order(matches, query.Sort, seed);
        var page = ordered.Skip(offset).Take(query.Limit).ToList();
        var photos = await PhotoLinksAsync(page, ct).ConfigureAwait(false);
        var nextCursor = offset + page.Count < ordered.Count ? WriteCursor(offset + page.Count, seed) : null;
        var unitName = UnitNameIn(language, service);
        var items = page.Select(match => ToItem(match, service, quantity, unitName, photos)).ToList();
        if (offset == 0)
        {
            await events.RecordAsync("search", new { serviceId = query.ServiceId, wardId = query.WardId, results = ordered.Count }, ct)
                .ConfigureAwait(false);
        }

        return new ProviderSearchResult(ordered.Count, nextCursor, items);
    }

    // ---------- request checks ----------

    private TimeSlot CheckSlot(ProviderSearchQuery query)
    {
        if (query.SlotEndUtc <= query.SlotStartUtc || query.SlotEndUtc - query.SlotStartUtc > TimeSpan.FromDays(1))
        {
            throw ProviderErrors.Field("slotEndUtc", "OUT_OF_RANGE");
        }

        if (query.SlotStartUtc <= clock.UtcNow.UtcDateTime)
        {
            throw ProviderErrors.Field("slotStartUtc", "DATE_IN_PAST", "Please choose a time in the future.");
        }

        if (!SlotGrid.IsOnGrid(query.SlotStartUtc))
        {
            throw ProviderErrors.Field("slotStartUtc", "SLOT_NOT_ON_GRID", "Times start on the hour or half hour.");
        }

        return new TimeSlot(query.SlotStartUtc, query.SlotEndUtc);
    }

    private static void CheckPriceFilter(ProviderSearchQuery query)
    {
        if (query.MinPrice is { } min && query.MaxPrice is { } max && min > max)
        {
            throw ProviderErrors.Field("minPrice", "OUT_OF_RANGE");
        }
    }

    // ---------- matching ----------

    /// <summary>A provider free at the chosen time, with what ordering and filtering need.</summary>
    private sealed record Match(CandidateProvider Provider, IReadOnlyList<BadgeType> Badges, bool IsNew,
        DateTime NextAvailableUtc);

    private Match ToMatch(ProviderCalendar calendar, Dictionary<long, List<BadgeType>> badges, TimeSlot chosen,
        TimeSpan slotLength)
    {
        var provider = calendar.Provider;
        var isNew = provider.RatingCount < options.Value.NewProviderReviewThreshold;
        var next = NextFreeSlot(calendar, chosen, slotLength);
        return new Match(provider, badges.GetValueOrDefault(provider.Id, []), isNew, next);
    }

    /// <summary>The earliest free start from now; never later than the chosen time, which is known to be free.</summary>
    private DateTime NextFreeSlot(ProviderCalendar calendar, TimeSlot chosen, TimeSpan slotLength)
    {
        var now = clock.UtcNow.UtcDateTime;
        for (var date = NepalCalendar.Today(clock); date <= SlotGrid.NepalDateOf(chosen.StartUtc); date = date.AddDays(1))
        {
            foreach (var slot in SlotGrid.SlotsOn(date, slotLength))
            {
                if (slot.StartUtc >= chosen.StartUtc)
                {
                    return chosen.StartUtc;
                }

                if (slot.StartUtc > now && calendar.IsFreeAt(slot))
                {
                    return slot.StartUtc;
                }
            }
        }

        return chosen.StartUtc;
    }

    private static bool PassesFilters(Match match, ProviderSearchQuery query)
    {
        var provider = match.Provider;
        if (query.Type is { } type && provider.Type != type)
        {
            return false;
        }

        if (query.MinRating is { } minRating && (match.IsNew || provider.RatingAverage < minRating))
        {
            return false;
        }

        if (provider.Rate < query.MinPrice || provider.Rate > query.MaxPrice)
        {
            return false;
        }

        return query.Badges.All(match.Badges.Contains);
    }

    /// <summary>Current labels per provider; a skill label counts only for this service's category.</summary>
    private async Task<Dictionary<long, List<BadgeType>>> BadgesAsync(List<long> providerIds, int categoryId,
        CancellationToken ct)
    {
        var rows = await db.Set<ProviderBadge>().AsNoTracking()
            .Where(b => providerIds.Contains(b.ProviderId) && b.RevokedAt == null)
            .Where(b => b.Badge != BadgeType.SkillChecked || b.CategoryId == categoryId)
            .Select(b => new { b.ProviderId, b.Badge })
            .ToListAsync(ct).ConfigureAwait(false);
        return rows.GroupBy(row => row.ProviderId)
            .ToDictionary(group => group.Key, group => group.Select(row => row.Badge).Distinct().Order().ToList());
    }

    // ---------- ordering ----------

    private List<Match> Order(List<Match> matches, SearchSort sort, int seed)
    {
        var recommended = matches
            .OrderBy(m => m.NextAvailableUtc)
            .ThenByDescending(m => m.IsNew ? null : m.Provider.RatingAverage)
            .ThenByDescending(m => m.Provider.CompletedJobCount)
            .ThenBy(m => m.Provider.PublicId)
            .ToList();
        return sort switch
        {
            SearchSort.Rating => recommended
                .OrderBy(m => m.IsNew)
                .ThenByDescending(m => m.IsNew ? null : m.Provider.RatingAverage)
                .ThenByDescending(m => m.Provider.CompletedJobCount)
                .ToList(),
            SearchSort.Price => recommended.OrderBy(m => m.Provider.Rate).ToList(),
            _ => GiveNewProvidersATopPlace(recommended, seed),
        };
    }

    /// <summary>
    /// When none of the top places shows a new provider, one new provider (picked by the cursor's seed, so every
    /// page of one search agrees) is moved into them.
    /// </summary>
    private List<Match> GiveNewProvidersATopPlace(List<Match> ordered, int seed)
    {
        var places = Math.Min(TopPlaces, ordered.Count);
        var newInTop = ordered.Take(places).Count(m => m.IsNew);
        var waiting = ordered.Skip(places).Where(m => m.IsNew).ToList();
        if (newInTop >= options.Value.NewProviderSlotsInTop5 || waiting.Count == 0)
        {
            return ordered;
        }

        var chosen = waiting[seed % waiting.Count];
        ordered.Remove(chosen);
        ordered.Insert(seed % places, chosen);
        return ordered;
    }

    // ---------- paging ----------

    /// <summary>The cursor keeps the position and the seed, so later pages follow the same order.</summary>
    private sealed record CursorData(int Offset, int Seed);

    private static (int Offset, int Seed) ReadCursor(string? cursor)
    {
        if (string.IsNullOrEmpty(cursor))
        {
            return (0, Random.Shared.Next(1, int.MaxValue));
        }

        try
        {
            var json = Encoding.UTF8.GetString(Convert.FromBase64String(cursor));
            var data = JsonSerializer.Deserialize<CursorData>(json);
            if (data is { Offset: >= 0, Seed: > 0 })
            {
                return (data.Offset, data.Seed);
            }
        }
        catch (Exception ex) when (ex is FormatException or JsonException)
        {
            // Treated as a bad cursor below.
        }

        throw ProviderErrors.Field("cursor", "INVALID_FORMAT");
    }

    private static string WriteCursor(int offset, int seed) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new CursorData(offset, seed))));

    // ---------- answer ----------

    private static SearchItem ToItem(Match match, Service service, int? quantity, string? unitName,
        Dictionary<long, FileLink> photos)
    {
        var provider = match.Provider;
        var estimatedTotal = quantity is { } amount ? provider.Rate * amount : provider.Rate;
        return new SearchItem(provider.PublicId, provider.Type, provider.DisplayName,
            provider.PhotoFileId is { } photoId ? photos.GetValueOrDefault(photoId) : null,
            match.Badges, match.IsNew ? null : provider.RatingAverage, provider.RatingCount,
            provider.CompletedJobCount, provider.MemberSince, match.IsNew, service.PriceBasis, provider.Rate, unitName,
            estimatedTotal, FreeAtSlot: true, match.NextAvailableUtc);
    }

    private static string? UnitNameIn(string language, Service service) =>
        LocalText.Pick(language, service.UnitNameEn, service.UnitNameNe);

    /// <summary>Signed links for the page's photos that passed the virus scan.</summary>
    private async Task<Dictionary<long, FileLink>> PhotoLinksAsync(List<Match> page, CancellationToken ct)
    {
        var ids = page.Select(m => m.Provider.PhotoFileId).OfType<long>().ToList();
        var stored = await db.Set<StoredFile>().AsNoTracking()
            .Where(f => ids.Contains(f.Id) && f.ScanStatus == FileScanStatus.Clean)
            .ToListAsync(ct).ConfigureAwait(false);
        return stored.ToDictionary(file => file.Id, files.Link);
    }
}
