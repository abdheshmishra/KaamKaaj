using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Bookings.Contracts;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Companies;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Application.Quotes.Contracts;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Customers;
using WorkerMarketplace.Core.Files;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Quotes;

namespace WorkerMarketplace.Application.Quotes;

/// <summary>
/// Requests for quotes as each side sees them. Customers see every answer but no provider contact details;
/// providers see the area (not the address), the customer's first name and only their own answer.
/// </summary>
public sealed class JobRequestQueries(
    IAppDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    CurrentProviderLookup providers,
    CurrentCompanyLookup companies,
    BookingLookups lookups,
    BookingSnapshots snapshots,
    QuoteVersions versions)
{
    public const string SelectQuote = "select-quote";
    public const string SelectInspection = "select-inspection";
    public const string CancelRequest = "cancel-request";
    public const string SubmitQuote = "submit-quote";
    public const string OfferInspection = "offer-inspection";
    public const string Decline = "decline";
    public const string ReviseQuote = "revise-quote";
    public const string WithdrawOffer = "withdraw-offer";

    /// <summary>GET /job-requests?status=Open,QuotesReceived — the customer's own requests, newest first.</summary>
    public async Task<JobRequestList> ListMineAsync(string? status, string? cursor, int? limit, string language,
        CancellationToken ct)
    {
        var customerId = currentUser.RequireUserId();
        var statuses = ParseStatuses(status);
        var after = ListCursor.Decode(cursor);
        var take = ListCursor.Limit(limit);
        var query = db.Set<JobRequest>().AsNoTracking().Where(r => r.CustomerUserId == customerId);
        if (statuses.Count > 0)
        {
            query = query.Where(r => statuses.Contains(r.Status));
        }

        if (after is not null)
        {
            query = query.Where(r => r.CreatedAt < after.SortValue
                                     || (r.CreatedAt == after.SortValue && r.Id < after.LastId));
        }

        var rows = await query.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id).Take(take + 1)
            .ToListAsync(ct).ConfigureAwait(false);
        string? nextCursor = null;
        if (rows.Count > take)
        {
            rows.RemoveAt(take);
            nextCursor = new ListCursor(rows[^1].CreatedAt, rows[^1].Id).Encode();
        }

        var ids = rows.Select(r => r.Id).ToList();
        var quoteCounts = await db.Set<Quote>().Where(q => q.JobRequestId != null && ids.Contains(q.JobRequestId.Value))
            .GroupBy(q => q.JobRequestId!.Value).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Count, ct).ConfigureAwait(false);
        var offerCounts = await db.Set<InspectionOffer>().Where(o => ids.Contains(o.JobRequestId))
            .GroupBy(o => o.JobRequestId).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Count, ct).ConfigureAwait(false);
        var bookings = await BookingIdsAsync(rows.Select(r => r.BookedBookingId), ct).ConfigureAwait(false);
        var services = await lookups.ServicesAsync(rows.Select(r => r.ServiceId), language, ct)
            .ConfigureAwait(false);

        var items = rows.Select(r => new JobRequestListItem(r.PublicId, ShownStatus(r), services[r.ServiceId],
                r.ExpiresAt, quoteCounts.GetValueOrDefault(r.Id), offerCounts.GetValueOrDefault(r.Id),
                r.BookedBookingId is { } bookingId ? bookings[bookingId] : null))
            .ToList();
        return new JobRequestList(items, nextCursor);
    }

    /// <summary>GET /job-requests/{id} — the customer's request with every answer.</summary>
    public async Task<JobRequestDetail> GetMineAsync(Guid jobRequestId, string language, CancellationToken ct)
    {
        var request = await MyRequestAsync(jobRequestId, ct).ConfigureAwait(false);
        var address = await db.Set<Address>().AsNoTracking().FirstAsync(a => a.Id == request.AddressId, ct)
            .ConfigureAwait(false);
        var quotes = await db.Set<Quote>().AsNoTracking().Where(q => q.JobRequestId == request.Id)
            .OrderBy(q => q.Id).ToListAsync(ct).ConfigureAwait(false);
        var latest = await db.Set<QuoteVersion>().AsNoTracking()
            .Where(v => quotes.Select(q => q.Id).Contains(v.QuoteId))
            .ToListAsync(ct).ConfigureAwait(false);
        var offers = await db.Set<InspectionOffer>().AsNoTracking().Where(o => o.JobRequestId == request.Id)
            .OrderBy(o => o.Id).ToListAsync(ct).ConfigureAwait(false);
        var recipients = await db.Set<JobRequestRecipient>().AsNoTracking()
            .Where(r => r.JobRequestId == request.Id).ToListAsync(ct).ConfigureAwait(false);
        var providerRefs = await lookups.ProvidersAsync(
            quotes.Select(q => q.ProviderId).Concat(offers.Select(o => o.ProviderId)), ct).ConfigureAwait(false);
        var services = await lookups.ServicesAsync([request.ServiceId], language, ct).ConfigureAwait(false);
        var bookings = await BookingIdsAsync([request.BookedBookingId], ct).ConfigureAwait(false);
        var now = clock.UtcNow.UtcDateTime;

        var quoteSummaries = quotes.Select(quote =>
            {
                var version = latest.Single(v => v.QuoteId == quote.Id && v.VersionNo == quote.CurrentVersionNo);
                return new QuoteSummary(quote.PublicId, providerRefs[quote.ProviderId], version.VersionNo,
                    version.Total, version.ValidUntil, ShownStatus(version, now), version.ProposedSlotStart,
                    version.ProposedSlotEnd);
            })
            .ToList();
        var offerSummaries = offers.Select(o => new InspectionOfferSummary(o.PublicId, providerRefs[o.ProviderId],
                o.Fee, o.TermsText, o.ProposedSlotStart, o.ProposedSlotEnd, o.ValidUntil, ShownStatus(o, now)))
            .ToList();

        var actions = new List<string>();
        var status = ShownStatus(request);
        if (status is JobRequestStatus.Open or JobRequestStatus.QuotesReceived)
        {
            if (quoteSummaries.Any(q => q.Status == QuoteVersionStatus.Submitted))
            {
                actions.Add(SelectQuote);
            }

            if (offerSummaries.Any(o => o.Status == InspectionOfferStatus.Offered))
            {
                actions.Add(SelectInspection);
            }

            actions.Add(CancelRequest);
        }

        return new JobRequestDetail(
            request.PublicId,
            status,
            services[request.ServiceId],
            request.Description,
            await PhotosAsync(request.Id, ct).ConfigureAwait(false),
            new RequestAddress(address.Label, await snapshots.AddressTextAsync(address, ct).ConfigureAwait(false)),
            request.PreferredFrom,
            request.PreferredTo,
            request.PreferredTimeOfDay,
            request.BudgetMin,
            request.BudgetMax,
            request.ExpiresAt,
            InvitedCount: recipients.Count,
            DeclinedCount: recipients.Count(r => r.Response == RecipientResponse.Declined),
            quoteSummaries,
            offerSummaries,
            request.BookedBookingId is { } bookingId ? bookings[bookingId] : null,
            actions);
    }

    /// <summary>
    /// GET /job-requests/{id}/quotes?sort=total:asc|rating:desc — every price with all its versions, for comparing.
    /// </summary>
    public async Task<QuoteComparison> CompareAsync(Guid jobRequestId, string? sort, CancellationToken ct)
    {
        if (sort is not (null or "total:asc" or "rating:desc"))
        {
            throw FieldErrors.Invalid("sort", "INVALID_VALUE");
        }

        var request = await MyRequestAsync(jobRequestId, ct).ConfigureAwait(false);
        var quotes = await db.Set<Quote>().AsNoTracking().Where(q => q.JobRequestId == request.Id)
            .ToListAsync(ct).ConfigureAwait(false);
        var views = await versions.ViewsOfAsync(quotes, ct).ConfigureAwait(false);
        var providerIds = quotes.Select(q => q.ProviderId).ToList();
        var refs = await lookups.ProvidersAsync(providerIds, ct).ConfigureAwait(false);
        var facts = await db.Set<Provider>().AsNoTracking().Where(p => providerIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, ct).ConfigureAwait(false);
        var badges = await db.Set<ProviderBadge>().AsNoTracking()
            .Where(b => providerIds.Contains(b.ProviderId) && b.RevokedAt == null)
            .Select(b => new { b.ProviderId, b.Badge })
            .ToListAsync(ct).ConfigureAwait(false);

        var items = quotes.Select(quote =>
            {
                var provider = facts[quote.ProviderId];
                var shown = refs[quote.ProviderId];
                var labels = badges.Where(b => b.ProviderId == quote.ProviderId).Select(b => b.Badge.ToString())
                    .Distinct().ToList();
                var all = views[quote.Id];
                return new ComparedQuote(quote.PublicId,
                    new ComparedProvider(shown.PublicId, shown.DisplayName, shown.Type, shown.PhotoUrl, labels,
                        provider.RatingAverage, provider.RatingCount, provider.CompletedJobCount),
                    all[^1], all);
            });
        var sorted = sort == "rating:desc"
            ? items.OrderByDescending(q => q.Provider.RatingAverage ?? 0).ThenBy(q => q.Latest.Total)
            : items.OrderBy(q => q.Latest.Total).ThenByDescending(q => q.Provider.RatingAverage ?? 0);
        return new QuoteComparison(sorted.ToList());
    }

    /// <summary>GET /provider/job-requests/{id} — an invited provider's view, with their own answer.</summary>
    public async Task<ProviderJobRequestView> GetForProviderAsync(Guid jobRequestId, string language,
        CancellationToken ct)
    {
        var provider = await providers.FindMyProviderAsync(ct).ConfigureAwait(false);
        var request = await db.Set<JobRequest>().AsNoTracking().FirstOrDefaultAsync(r => r.PublicId == jobRequestId, ct)
            .ConfigureAwait(false);
        var recipient = request is null
            ? null
            : await db.Set<JobRequestRecipient>().AsNoTracking()
                .FirstOrDefaultAsync(r => r.JobRequestId == request.Id && r.ProviderId == provider.Id, ct)
                .ConfigureAwait(false);
        if (request is null || recipient is null)
        {
            throw request is not null && provider.Type == ProviderType.Company
                ? await companies.DenyOtherCompanyAsync("JobRequest", jobRequestId, ct).ConfigureAwait(false)
                : AppException.NotFound();
        }

        var quote = await db.Set<Quote>().AsNoTracking()
            .FirstOrDefaultAsync(q => q.JobRequestId == request.Id && q.ProviderId == provider.Id, ct)
            .ConfigureAwait(false);
        QuoteVersionView? myQuote = null;
        if (quote is not null)
        {
            var all = await versions.ViewsOfAsync([quote], ct).ConfigureAwait(false);
            myQuote = all[quote.Id][^1];
        }

        var offer = await db.Set<InspectionOffer>().AsNoTracking()
            .Where(o => o.JobRequestId == request.Id && o.ProviderId == provider.Id)
            .OrderByDescending(o => o.Id).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        var inspectionFee = await db.Set<Service>().Where(s => s.Id == request.ServiceId)
            .Select(s => s.InspectionFee).FirstAsync(ct).ConfigureAwait(false);
        var services = await lookups.ServicesAsync([request.ServiceId], language, ct).ConfigureAwait(false);
        var areas = await lookups.AreasAsync([request.WardId], language, ct).ConfigureAwait(false);
        var firstNames = await lookups.FirstNamesAsync([request.CustomerUserId], ct).ConfigureAwait(false);

        var status = ShownStatus(request);
        var open = status is JobRequestStatus.Open or JobRequestStatus.QuotesReceived
                   && provider.Status == ProviderStatus.Approved;
        var actions = new List<string>();
        if (open && recipient.Response == RecipientResponse.Pending)
        {
            actions.Add(SubmitQuote);
            if (inspectionFee is not null)
            {
                actions.Add(OfferInspection);
            }

            actions.Add(Decline);
        }

        if (open && recipient.Response == RecipientResponse.Quoted)
        {
            actions.Add(ReviseQuote);
        }

        if (offer?.Status == InspectionOfferStatus.Offered)
        {
            actions.Add(WithdrawOffer);
        }

        return new ProviderJobRequestView(
            request.PublicId,
            status,
            services[request.ServiceId],
            request.Description,
            await PhotosAsync(request.Id, ct).ConfigureAwait(false),
            areas[request.WardId],
            new CustomerFirstName(firstNames.GetValueOrDefault(request.CustomerUserId)),
            request.PreferredFrom,
            request.PreferredTo,
            request.PreferredTimeOfDay,
            request.BudgetMin,
            request.BudgetMax,
            request.ExpiresAt,
            inspectionFee,
            new MyJobRequestResponse(recipient.Response, myQuote,
                offer is null ? null : JobRequestAnswerService.ViewOf(offer)),
            actions);
    }

    /// <summary>
    /// Open, unexpired requests the provider was invited to, soonest to expire first. Shown at the top of the
    /// provider's inbox (and the company's "new" list). Suspended providers get no new requests.
    /// </summary>
    internal async Task<IReadOnlyList<OpenJobRequestItem>> OpenForAsync(Provider provider, string language,
        CancellationToken ct)
    {
        if (provider.Status != ProviderStatus.Approved)
        {
            return [];
        }

        var now = clock.UtcNow.UtcDateTime;
        var rows = await (from recipient in db.Set<JobRequestRecipient>().AsNoTracking()
                          join request in db.Set<JobRequest>().AsNoTracking()
                              on recipient.JobRequestId equals request.Id
                          where recipient.ProviderId == provider.Id
                                && (request.Status == JobRequestStatus.Open
                                    || request.Status == JobRequestStatus.QuotesReceived)
                                && request.ExpiresAt > now
                                && recipient.Response != RecipientResponse.Declined
                          orderby request.ExpiresAt
                          select new { request, recipient.Response })
            .Take(ListCursor.MaxLimit)
            .ToListAsync(ct).ConfigureAwait(false);
        var services = await lookups.ServicesAsync(rows.Select(r => r.request.ServiceId), language, ct)
            .ConfigureAwait(false);
        var areas = await lookups.AreasAsync(rows.Select(r => r.request.WardId), language, ct).ConfigureAwait(false);
        return rows.Select(r => new OpenJobRequestItem(r.request.PublicId, r.request.Status,
                services[r.request.ServiceId], areas[r.request.WardId], r.request.PreferredFrom,
                r.request.PreferredTo, r.request.PreferredTimeOfDay, r.request.BudgetMax, r.request.ExpiresAt,
                r.Response))
            .ToList();
    }

    private async Task<JobRequest> MyRequestAsync(Guid jobRequestId, CancellationToken ct)
    {
        var customerId = currentUser.RequireUserId();
        return await db.Set<JobRequest>().AsNoTracking()
                   .FirstOrDefaultAsync(r => r.PublicId == jobRequestId && r.CustomerUserId == customerId, ct)
                   .ConfigureAwait(false)
               ?? throw AppException.NotFound();
    }

    /// <summary>Clean photos only: a file still being scanned, or one that failed, is not shown.</summary>
    private async Task<IReadOnlyList<FileRef>> PhotosAsync(long jobRequestId, CancellationToken ct) =>
        await (from photo in db.Set<BookingFile>().AsNoTracking()
               join file in db.Set<StoredFile>().AsNoTracking() on photo.FileId equals file.Id
               where photo.JobRequestId == jobRequestId && file.ScanStatus == FileScanStatus.Clean
               orderby photo.Id
               select new FileRef(file.PublicId))
            .ToListAsync(ct).ConfigureAwait(false);

    private async Task<Dictionary<long, Guid>> BookingIdsAsync(IEnumerable<long?> bookingIds, CancellationToken ct)
    {
        var ids = bookingIds.OfType<long>().Distinct().ToList();
        return await db.Set<Booking>().AsNoTracking().Where(b => ids.Contains(b.Id))
            .ToDictionaryAsync(b => b.Id, b => b.PublicId, ct).ConfigureAwait(false);
    }

    /// <summary>A request past its expiry shows as expired even before the timer has marked it.</summary>
    private JobRequestStatus ShownStatus(JobRequest request) =>
        request.Status is JobRequestStatus.Open or JobRequestStatus.QuotesReceived
        && request.ExpiresAt <= clock.UtcNow.UtcDateTime
            ? JobRequestStatus.Expired
            : request.Status;

    private static QuoteVersionStatus ShownStatus(QuoteVersion version, DateTime now) =>
        version.Status == QuoteVersionStatus.Submitted && version.ValidUntil <= now
            ? QuoteVersionStatus.Expired
            : version.Status;

    private static InspectionOfferStatus ShownStatus(InspectionOffer offer, DateTime now) =>
        offer.Status == InspectionOfferStatus.Offered && offer.ValidUntil <= now
            ? InspectionOfferStatus.Expired
            : offer.Status;

    private static List<JobRequestStatus> ParseStatuses(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        var statuses = new List<JobRequestStatus>();
        foreach (var part in text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!Enum.TryParse<JobRequestStatus>(part, ignoreCase: false, out var status))
            {
                throw FieldErrors.Invalid("status", "INVALID_VALUE");
            }

            statuses.Add(status);
        }

        return statuses;
    }
}
