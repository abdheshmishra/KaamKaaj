using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Bookings.Contracts;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Operations;

namespace WorkerMarketplace.Application.Bookings;

/// <summary>
/// GET /bookings/{id}/timeline: the status history, oldest first. Open to both sides of the booking — the customer,
/// the worker or company admin of its provider, and the member the job is (or was) assigned to.
/// </summary>
public sealed class BookingTimelineQuery(IAppDbContext db, VisibleBookings visible)
{
    private const int DefaultLimit = 50;

    public async Task<BookingPage<TimelineItem>> ListAsync(Guid bookingId, string? cursorText, int? limit,
        string language, CancellationToken ct)
    {
        var booking = await visible.FindAsync(bookingId, ct).ConfigureAwait(false);
        var cursor = ListCursor.Decode(cursorText);
        var take = ListCursor.Limit(limit ?? DefaultLimit);
        var afterId = cursor?.LastId ?? 0;
        var rows = await (from change in db.Set<BookingStatusChange>().AsNoTracking()
                          join reason in db.Set<ReasonCode>().AsNoTracking()
                              on change.ReasonCodeId equals reason.Id into reasons
                          from reason in reasons.DefaultIfEmpty()
                          where change.BookingId == booking.Id && change.Id > afterId
                          orderby change.Id
                          select new
                          {
                              change.Id, change.OccurredAt, change.FromStatus, change.ToStatus, change.Action,
                              change.ActorRole, LabelEn = (string?)reason.LabelEn, LabelNe = (string?)reason.LabelNe,
                          })
            .Take(take + 1)
            .ToListAsync(ct).ConfigureAwait(false);

        string? nextCursor = null;
        if (rows.Count > take)
        {
            rows.RemoveAt(take);
            nextCursor = new ListCursor(null, rows[^1].Id).Encode();
        }

        var items = rows.Select(r => new TimelineItem(r.OccurredAt, r.FromStatus, r.ToStatus, r.Action, r.ActorRole,
                LocalText.Pick(language, r.LabelEn, r.LabelNe)))
            .ToList();
        return new BookingPage<TimelineItem>(items, nextCursor);
    }
}
