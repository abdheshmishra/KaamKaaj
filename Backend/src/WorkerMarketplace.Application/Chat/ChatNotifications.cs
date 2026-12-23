using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Communication;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Chat;

/// <summary>
/// Chat messages in the notification list (FR-NOT-006, API §10.0): every message is pushed, but each person keeps one
/// unread "new messages" entry per booking — the newest replaces the older ones, with the count in its title. A message
/// the person has already read (they had the chat open) adds a read entry and no push.
/// </summary>
public sealed class ChatNotifications(IAppDbContext db, IClock clock)
{
    public const string Type = "message.new";
    public const string EventType = "message.created";

    /// <summary>Adjusts the planned entries of a <c>message.created</c> event before they are saved.</summary>
    public async Task GroupAsync(IReadOnlyList<Notification> planned, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(planned);
        foreach (var notification in planned.Where(n => n.Type == Type && n.BookingId != null))
        {
            var bookingId = notification.BookingId!.Value;
            var userId = notification.UserId;
            var conversationId = await db.Set<Conversation>().AsNoTracking().Where(c => c.BookingId == bookingId)
                .Select(c => c.Id).FirstOrDefaultAsync(ct).ConfigureAwait(false);
            var readUpTo = await db.Set<ConversationMember>().AsNoTracking()
                .Where(m => m.ConversationId == conversationId && m.UserId == userId)
                .Select(m => m.LastReadMessageId).FirstOrDefaultAsync(ct).ConfigureAwait(false) ?? 0;
            var unread = await db.Set<ChatMessage>().CountAsync(m => m.ConversationId == conversationId
                                                                     && m.Id > readUpTo && m.SenderUserId != userId, ct)
                .ConfigureAwait(false);

            var older = await db.Set<Notification>()
                .Where(n => n.UserId == userId && n.BookingId == bookingId && n.Type == Type && n.ReadAt == null)
                .ToListAsync(ct).ConfigureAwait(false);
            db.Set<Notification>().RemoveRange(older);

            if (unread == 0)
            {
                var now = clock.UtcNow.UtcDateTime;
                notification.ReadAt = now;
                notification.DeliveredAt = now; // already seen in the open chat: no push
                continue;
            }

            if (unread > 1)
            {
                var language = await db.Set<User>().AsNoTracking().Where(u => u.Id == userId)
                    .Select(u => u.PreferredLanguage).FirstOrDefaultAsync(ct).ConfigureAwait(false);
                notification.Title = language == "ne" ? $"{unread} नयाँ सन्देश" : $"{unread} new messages";
            }
        }
    }
}
