using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Communication;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Quotes;

namespace WorkerMarketplace.Application.Quotes;

/// <summary>
/// When a booking made from a request ends before the provider accepted it (declined, no answer, or cancelled), the
/// customer gets their request back: the other providers' prices and offers can be chosen again, unless they have
/// expired. A request past its own expiry stays expired.
/// </summary>
public sealed class JobRequestReopener(IAppDbContext db, IClock clock, OutboxWriter outbox)
{
    /// <summary>Called inside the transaction that cancels the booking; the caller saves.</summary>
    internal async Task ReopenAsync(Booking booking, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(booking);
        if (booking.JobRequestId is not { } jobRequestId)
        {
            return;
        }

        var request = await db.Set<JobRequest>().FirstAsync(r => r.Id == jobRequestId, ct).ConfigureAwait(false);
        if (request.Status != JobRequestStatus.Booked || request.BookedBookingId != booking.Id)
        {
            return;
        }

        var now = clock.UtcNow.UtcDateTime;
        request.BookedBookingId = null;
        request.Status = request.ExpiresAt <= now ? JobRequestStatus.Expired : JobRequestStatus.QuotesReceived;

        // Providers who already had a booking from this request don't come back; one answer per provider.
        var providersTried = await db.Set<Booking>()
            .Where(b => b.JobRequestId == jobRequestId)
            .Select(b => b.ProviderId)
            .ToListAsync(ct).ConfigureAwait(false);
        var stillOpen = request.Status == JobRequestStatus.QuotesReceived;

        var versions = await (from version in db.Set<QuoteVersion>()
                              join quote in db.Set<Quote>() on version.QuoteId equals quote.Id
                              where quote.JobRequestId == jobRequestId
                                    && version.VersionNo == quote.CurrentVersionNo
                                    && (version.Status == QuoteVersionStatus.Selected
                                        || version.Status == QuoteVersionStatus.NotSelected)
                              select new { version, quote.ProviderId })
            .ToListAsync(ct).ConfigureAwait(false);
        foreach (var row in versions)
        {
            row.version.Status = !stillOpen || providersTried.Contains(row.ProviderId)
                ? QuoteVersionStatus.NotSelected
                : row.version.ValidUntil <= now ? QuoteVersionStatus.Expired : QuoteVersionStatus.Submitted;
        }

        var offers = await db.Set<InspectionOffer>()
            .Where(o => o.JobRequestId == jobRequestId
                        && (o.Status == InspectionOfferStatus.Selected
                            || o.Status == InspectionOfferStatus.NotSelected))
            .ToListAsync(ct).ConfigureAwait(false);
        foreach (var offer in offers)
        {
            offer.Status = !stillOpen || providersTried.Contains(offer.ProviderId)
                ? InspectionOfferStatus.NotSelected
                : offer.ValidUntil <= now ? InspectionOfferStatus.Expired : InspectionOfferStatus.Offered;
        }

        if (stillOpen)
        {
            outbox.Add("job-request.reopened", new { jobRequestId = request.PublicId },
                $"job-request.reopened:{request.PublicId}:{booking.PublicId}");
        }
    }
}
