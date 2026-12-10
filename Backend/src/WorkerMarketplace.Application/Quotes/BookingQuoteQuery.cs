using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Quotes.Contracts;
using WorkerMarketplace.Core.Quotes;

namespace WorkerMarketplace.Application.Quotes;

/// <summary>
/// GET /bookings/{id}/quotes: every price on the booking with all its versions, for both sides of the booking.
/// The current total counts only approved prices; extra work still waiting for the customer is left out.
/// </summary>
public sealed class BookingQuoteQuery(VisibleBookings visible, BookingQuoteLinks links, QuoteVersions versions)
{
    public async Task<BookingQuoteList> ListAsync(Guid bookingId, CancellationToken ct)
    {
        var booking = await visible.FindAsync(bookingId, ct).ConfigureAwait(false);
        var quotes = await links.QuotesOfAsync(booking, ct).ConfigureAwait(false);
        var views = await versions.ViewsOfAsync(quotes, ct).ConfigureAwait(false);
        var threads = quotes
            .Select(q => new BookingQuoteThread(q.PublicId, q.Purpose, views[q.Id][^1], views[q.Id]))
            .ToList();
        var pending = threads.Count(t => t.Latest.Status == QuoteVersionStatus.Submitted);
        return new BookingQuoteList(threads, pending, booking.FinalAmount ?? booking.EstimatedTotal);
    }
}
