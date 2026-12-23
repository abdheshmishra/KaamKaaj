using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Communication;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Application.Notifications;

/// <summary>A person's notification list (API §10): read, mark one read, mark all read. Own rows only.</summary>
public sealed class NotificationService(IAppDbContext db, IClock clock)
{
    /// <summary>
    /// The side a list shows: the one asked for, else the session's app (customer app → customer side, provider app →
    /// provider side); the website, which has both modes, sees both.
    /// </summary>
    public async Task<NotificationSide?> SideForAsync(long userId, Guid? sessionId, string? requested, CancellationToken ct)
    {
        if (Enum.TryParse<NotificationSide>(requested, ignoreCase: true, out var side))
        {
            return side;
        }

        var app = await db.Set<UserSession>().AsNoTracking()
            .Where(s => s.PublicId == sessionId && s.UserId == userId).Select(s => (ClientApp?)s.App)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        return app switch
        {
            ClientApp.CustomerApp => NotificationSide.Customer,
            ClientApp.ProviderApp => NotificationSide.Provider,
            _ => null,
        };
    }

    /// <summary>GET /notifications — newest first.</summary>
    public async Task<NotificationPage> ListAsync(long userId, NotificationSide? side, bool unreadOnly, string? cursorText,
        int? limit, CancellationToken ct)
    {
        var cursor = ListCursor.Decode(cursorText);
        var take = ListCursor.Limit(limit ?? ListCursor.DefaultLimit);
        var mine = Mine(userId, side);
        var query = unreadOnly ? mine.Where(n => n.ReadAt == null) : mine;
        if (cursor is not null)
        {
            query = query.Where(n => n.Id < cursor.LastId);
        }

        var rows = await (from n in query
                          join b in db.Set<Booking>().AsNoTracking() on n.BookingId equals b.Id into bookings
                          from b in bookings.DefaultIfEmpty()
                          join c in db.Set<SupportCase>().AsNoTracking() on n.CaseId equals c.Id into cases
                          from c in cases.DefaultIfEmpty()
                          orderby n.Id descending
                          select new
                          {
                              n.Id, n.PublicId, n.Type, n.Side, n.Title, n.Body, BookingId = (Guid?)b.PublicId,
                              CaseId = (Guid?)c.PublicId, n.DeepLink, n.CreatedAt, n.ReadAt,
                          })
            .Take(take + 1)
            .ToListAsync(ct).ConfigureAwait(false);

        string? nextCursor = null;
        if (rows.Count > take)
        {
            rows.RemoveAt(take);
            nextCursor = new ListCursor(null, rows[^1].Id).Encode();
        }

        var unread = await mine.CountAsync(n => n.ReadAt == null, ct).ConfigureAwait(false);
        var items = rows.Select(r => new NotificationItem(r.PublicId, r.Type, r.Side.ToString(), r.Title, r.Body,
            r.BookingId, r.CaseId, r.DeepLink, r.CreatedAt, r.ReadAt)).ToList();
        return new NotificationPage(items, nextCursor, unread);
    }

    /// <summary>POST /notifications/{id}/read — the first read time is kept; someone else's gives 404.</summary>
    public async Task MarkReadAsync(long userId, Guid notificationId, CancellationToken ct)
    {
        var notification = await db.Set<Notification>()
            .FirstOrDefaultAsync(n => n.PublicId == notificationId && n.UserId == userId, ct).ConfigureAwait(false)
            ?? throw AppException.NotFound();
        if (notification.ReadAt is null)
        {
            notification.ReadAt = clock.UtcNow.UtcDateTime;
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// POST /notifications/read-all — up to the given one (newer ones that arrived meanwhile stay unread), or all.
    /// </summary>
    public async Task<ReadAllResult> MarkAllReadAsync(long userId, NotificationSide? side, ReadAllRequest? input,
        CancellationToken ct)
    {
        var query = Mine(userId, side).Where(n => n.ReadAt == null);
        if (input?.UpToNotificationId is { } upTo)
        {
            var lastId = await db.Set<Notification>().AsNoTracking()
                .Where(n => n.PublicId == upTo && n.UserId == userId).Select(n => (long?)n.Id)
                .FirstOrDefaultAsync(ct).ConfigureAwait(false) ?? throw AppException.NotFound();
            query = query.Where(n => n.Id <= lastId);
        }

        var now = clock.UtcNow.UtcDateTime;
        var marked = await query.ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, now)
            .SetProperty(n => n.UpdatedAt, now).SetProperty(n => n.UpdatedByUserId, userId), ct).ConfigureAwait(false);
        return new ReadAllResult(marked);
    }

    private IQueryable<Notification> Mine(long userId, NotificationSide? side) =>
        db.Set<Notification>().AsNoTracking().Where(n => n.UserId == userId && (side == null || n.Side == side));
}
