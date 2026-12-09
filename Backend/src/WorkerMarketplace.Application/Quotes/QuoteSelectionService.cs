using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Bookings.Contracts;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Discovery;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Application.Quotes.Contracts;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Customers;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Quotes;

namespace WorkerMarketplace.Application.Quotes;

/// <summary>
/// The customer chooses one answer to their request: a price or an inspection visit. That makes a booking request at
/// the time the provider proposed, which the provider then accepts or declines as usual. Every other answer is set
/// aside (it comes back if this booking falls through before acceptance).
/// </summary>
public sealed class QuoteSelectionService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    IBookingCalendar calendar,
    EligibleProviderFinder finder,
    BookingHistory history,
    BookingSnapshots snapshots)
{
    /// <summary>POST /job-requests/{id}/quotes/{quoteId}/select.</summary>
    public async Task<BookingSummary> SelectQuoteAsync(Guid jobRequestId, Guid quoteId, SelectQuoteRequest input,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var request = await MyRequestAsync(jobRequestId, ct).ConfigureAwait(false);
        var quote = await db.Set<Quote>().AsNoTracking()
                        .FirstOrDefaultAsync(q => q.PublicId == quoteId && q.JobRequestId == request.Id, ct)
                        .ConfigureAwait(false)
                    ?? throw AppException.NotFound();

        return await BookAsync(request, quote.ProviderId, input.PaymentMethod!, async (booking, now) =>
        {
            var version = await db.Set<QuoteVersion>()
                              .FirstOrDefaultAsync(v => v.QuoteId == quote.Id && v.VersionNo == input.VersionNo, ct)
                              .ConfigureAwait(false)
                          ?? throw AppException.NotFound();
            await db.Entry(version).ReloadAsync(ct).ConfigureAwait(false);
            var latestNo = await db.Set<Quote>().Where(q => q.Id == quote.Id).Select(q => q.CurrentVersionNo)
                .FirstAsync(ct).ConfigureAwait(false);
            if (version.VersionNo != latestNo || version.Status == QuoteVersionStatus.Superseded)
            {
                throw QuoteErrors.Superseded(latestNo);
            }

            if (version.Status == QuoteVersionStatus.Expired || version.ValidUntil <= now)
            {
                throw QuoteErrors.Expired();
            }

            if (version.Status != QuoteVersionStatus.Submitted)
            {
                throw QuoteErrors.QuoteGone();
            }

            version.Status = QuoteVersionStatus.Selected;
            version.DecidedByUserId = booking.CustomerUserId;
            version.DecidedAt = now;
            version.DecisionChannel = await ChannelAsync(booking.CustomerUserId, ct).ConfigureAwait(false);
            booking.BookingType = BookingType.Quotation;
            booking.EstimatedTotal = version.Total;
            return new TimeSlot(version.ProposedSlotStart!.Value, version.ProposedSlotEnd!.Value);
        }, ct).ConfigureAwait(false);
    }

    /// <summary>POST /job-requests/{id}/inspection-offers/{offerId}/select.</summary>
    public async Task<BookingSummary> SelectInspectionAsync(Guid jobRequestId, Guid offerId,
        SelectInspectionRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var request = await MyRequestAsync(jobRequestId, ct).ConfigureAwait(false);
        var offerKey = await db.Set<InspectionOffer>().AsNoTracking()
                           .Where(o => o.PublicId == offerId && o.JobRequestId == request.Id)
                           .Select(o => new { o.Id, o.ProviderId })
                           .FirstOrDefaultAsync(ct).ConfigureAwait(false)
                       ?? throw AppException.NotFound();

        return await BookAsync(request, offerKey.ProviderId, input.PaymentMethod!, async (booking, now) =>
        {
            var offer = await db.Set<InspectionOffer>().FirstAsync(o => o.Id == offerKey.Id, ct)
                .ConfigureAwait(false);
            await db.Entry(offer).ReloadAsync(ct).ConfigureAwait(false);
            if (offer.Status != InspectionOfferStatus.Offered || offer.ValidUntil <= now)
            {
                throw QuoteErrors.OfferGone();
            }

            offer.Status = InspectionOfferStatus.Selected;
            booking.BookingType = BookingType.Inspection;
            booking.InspectionOfferId = offer.Id;
            booking.InspectionFee = offer.Fee;
            booking.EstimatedTotal = offer.Fee;
            return new TimeSlot(offer.ProposedSlotStart, offer.ProposedSlotEnd);
        }, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// The shared steps: under the provider lock, check the request is still open, mark the chosen answer, check the
    /// provider can still come at that time, save the booking and set every other answer aside.
    /// </summary>
    private async Task<BookingSummary> BookAsync(JobRequest requestKey, long providerId, string paymentMethod,
        Func<Booking, DateTime, Task<TimeSlot>> choose, CancellationToken ct)
    {
        Booking? booking = null;
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async attemptToken =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(attemptToken).ConfigureAwait(false);
            await calendar.LockProviderAsync(providerId, attemptToken).ConfigureAwait(false);
            var request = await db.Set<JobRequest>().FirstAsync(r => r.Id == requestKey.Id, attemptToken)
                .ConfigureAwait(false);
            await db.Entry(request).ReloadAsync(attemptToken).ConfigureAwait(false);
            var now = clock.UtcNow.UtcDateTime;
            if (request.Status is not (JobRequestStatus.Open or JobRequestStatus.QuotesReceived)
                || request.ExpiresAt <= now)
            {
                throw QuoteErrors.Closed(request.ExpiresAt <= now ? JobRequestStatus.Expired : request.Status);
            }

            booking = await NewBookingAsync(request, providerId, paymentMethod, attemptToken).ConfigureAwait(false);
            var slot = await choose(booking, now).ConfigureAwait(false);
            if (slot.StartUtc <= now)
            {
                throw FieldErrors.Invalid("versionNo", "IN_THE_PAST", "The proposed time has already passed.");
            }

            await EnsureProviderCanComeAsync(request, providerId, slot, attemptToken).ConfigureAwait(false);
            var provider = await db.Set<Provider>().AsNoTracking().FirstAsync(p => p.Id == providerId, attemptToken)
                .ConfigureAwait(false);
            booking.SlotStart = slot.StartUtc;
            booking.SlotEnd = slot.EndUtc;
            booking.ResponseDueAt = snapshots.ResponseWindow(slot).DueAtUtc;
            booking.AssignDueAt = snapshots.AssignDueAt(provider.Type, slot.StartUtc);
            db.Set<Booking>().Add(booking);
            await db.SaveChangesAsync(attemptToken).ConfigureAwait(false);

            await SetOthersAsideAsync(request.Id, attemptToken).ConfigureAwait(false);
            request.Status = JobRequestStatus.Booked;
            request.BookedBookingId = booking.Id;
            history.Record(booking, null, BookingActions.Create, booking.CustomerUserId, ActorRoles.Customer, now);
            await db.SaveChangesOrFailIfChangedAsync(attemptToken).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(attemptToken).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);

        return new BookingSummary(booking!.PublicId, booking.BookingNumber, booking.BookingType, booking.Status,
            AllowedActions.For(booking, BookingCaller.Customer, clock.UtcNow.UtcDateTime),
            ResponseDueAtUtc: booking.ResponseDueAt, EstimatedTotal: booking.EstimatedTotal);
    }

    /// <summary>
    /// The provider still offers the service in the area and has room at that time: an individual has no other job
    /// then; a company has a free team member.
    /// </summary>
    private async Task EnsureProviderCanComeAsync(JobRequest request, long providerId, TimeSlot slot,
        CancellationToken ct)
    {
        var service = await db.Set<Service>().AsNoTracking().FirstAsync(s => s.Id == request.ServiceId, ct)
            .ConfigureAwait(false);
        var day = SlotGrid.NepalDateOf(slot.StartUtc);
        var found = await finder.FindAsync(service, request.WardId, day, day, providerId, ct, forQuotes: true)
            .ConfigureAwait(false);
        var provider = found.FirstOrDefault() ?? throw BookingErrors.Unavailable();
        var hasRoom = provider.Provider.Type == ProviderType.Individual
            ? !provider.IsBookedAt(slot, exceptBookingId: null)
            : provider.HasRoomAt(slot, exceptBookingId: null);
        if (!hasRoom)
        {
            throw BookingErrors.Taken();
        }
    }

    /// <summary>Every other price and offer still waiting becomes "not selected".</summary>
    private async Task SetOthersAsideAsync(long jobRequestId, CancellationToken ct)
    {
        var waiting = await (from version in db.Set<QuoteVersion>()
                             join quote in db.Set<Quote>() on version.QuoteId equals quote.Id
                             where quote.JobRequestId == jobRequestId
                                   && version.Status == QuoteVersionStatus.Submitted
                             select version)
            .ToListAsync(ct).ConfigureAwait(false);
        waiting.ForEach(v => v.Status = QuoteVersionStatus.NotSelected);
        var offers = await db.Set<InspectionOffer>()
            .Where(o => o.JobRequestId == jobRequestId && o.Status == InspectionOfferStatus.Offered)
            .ToListAsync(ct).ConfigureAwait(false);
        offers.ForEach(o => o.Status = InspectionOfferStatus.NotSelected);
    }

    private async Task<Booking> NewBookingAsync(JobRequest request, long providerId, string paymentMethod,
        CancellationToken ct)
    {
        var address = await db.Set<Address>().AsNoTracking().FirstAsync(a => a.Id == request.AddressId, ct)
            .ConfigureAwait(false);
        return new Booking
        {
            BookingNumber = await calendar.NextBookingNumberAsync(ct).ConfigureAwait(false),
            CustomerUserId = request.CustomerUserId,
            ProviderId = providerId,
            ServiceId = request.ServiceId,
            JobRequestId = request.Id,
            AddressId = address.Id,
            WardId = address.WardId,
            AddressText = await snapshots.AddressTextAsync(address, ct).ConfigureAwait(false),
            Latitude = address.Latitude,
            Longitude = address.Longitude,
            Description = request.Description,
            CommissionPercent = await snapshots.CommissionPercentAsync(request.CategoryId, ct).ConfigureAwait(false),
            PaymentMethod = Enum.Parse<PaymentMethod>(paymentMethod),
        };
    }

    /// <summary>The customer's own request; restricted and unfinished accounts can't book.</summary>
    private async Task<JobRequest> MyRequestAsync(Guid jobRequestId, CancellationToken ct)
    {
        var customerId = currentUser.RequireUserId();
        var status = await db.Set<User>().Where(u => u.Id == customerId).Select(u => u.Status)
            .FirstAsync(ct).ConfigureAwait(false);
        if (status == UserStatus.PendingProfile)
        {
            throw BookingErrors.ProfileNotFinished();
        }

        return await db.Set<JobRequest>().AsNoTracking()
                   .FirstOrDefaultAsync(r => r.PublicId == jobRequestId && r.CustomerUserId == customerId, ct)
                   .ConfigureAwait(false)
               ?? throw AppException.NotFound();
    }

    /// <summary>The website or the app, from the customer's most recent session.</summary>
    private async Task<DecisionChannel> ChannelAsync(long customerId, CancellationToken ct)
    {
        var platform = await db.Set<UserSession>().AsNoTracking()
            .Where(s => s.UserId == customerId && s.RevokedAt == null)
            .OrderByDescending(s => s.LastSeenAt)
            .Select(s => s.Platform)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        return platform == "web" ? DecisionChannel.Web : DecisionChannel.App;
    }
}
