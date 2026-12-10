using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Quotes;

namespace WorkerMarketplace.Application.Quotes;

/// <summary>
/// Which prices belong to which booking. A price sent on a booking points at it directly; the price a customer chose
/// from their request belongs to the booking that choice made.
/// </summary>
public sealed class BookingQuoteLinks(IAppDbContext db)
{
    /// <summary>The booking the quote is on, or null while it is still an answer to an open request.</summary>
    internal async Task<Booking?> BookingOfAsync(Quote quote, CancellationToken ct)
    {
        if (quote.BookingId is { } bookingId)
        {
            return await db.Set<Booking>().FirstAsync(b => b.Id == bookingId, ct).ConfigureAwait(false);
        }

        var bookedId = await db.Set<JobRequest>().Where(r => r.Id == quote.JobRequestId)
            .Select(r => r.BookedBookingId).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        return bookedId is null
            ? null
            : await db.Set<Booking>()
                .FirstOrDefaultAsync(b => b.Id == bookedId && b.ProviderId == quote.ProviderId, ct)
                .ConfigureAwait(false);
    }

    /// <summary>
    /// Every price on the booking: the price chosen from the request (if any), then those sent on the booking.
    /// </summary>
    internal async Task<List<Quote>> QuotesOfAsync(Booking booking, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(booking);
        return await db.Set<Quote>()
            .Where(q => q.BookingId == booking.Id
                        || (booking.BookingType == BookingType.Quotation && q.BookingId == null
                            && q.JobRequestId == booking.JobRequestId && q.ProviderId == booking.ProviderId))
            .OrderBy(q => q.Id)
            .ToListAsync(ct).ConfigureAwait(false);
    }

    /// <summary>The main price (not extra work); null until the provider has sent one.</summary>
    internal async Task<Quote?> MainQuoteAsync(Booking booking, CancellationToken ct)
    {
        var quotes = await QuotesOfAsync(booking, ct).ConfigureAwait(false);
        return quotes.FirstOrDefault(IsMain);
    }

    internal static bool IsMain(Quote quote) => quote.Purpose != QuotePurpose.ExtraWork;

    /// <summary>Extra-work prices still waiting for the customer; work can't be handed in meanwhile.</summary>
    internal Task<bool> HasPendingExtraWorkAsync(long bookingId, CancellationToken ct) =>
        (from version in db.Set<QuoteVersion>()
         join quote in db.Set<Quote>() on version.QuoteId equals quote.Id
         where quote.BookingId == bookingId && quote.Purpose == QuotePurpose.ExtraWork
               && version.Status == QuoteVersionStatus.Submitted
         select version.Id).AnyAsync(ct);
}
