using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Chat.Contracts;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Communication;
using WorkerMarketplace.Application.Files;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Application.Realtime;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Communication;
using WorkerMarketplace.Core.Files;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Chat;

/// <summary>
/// The booking chat (API §9, FR-COMM-001…003): my conversations, a chat's messages, sending, marking read and
/// reporting. Only the booking's parties (customer, individual worker, company admins, the member who has or had the
/// job) can open it; anyone else gets "not found". Staff can't use these endpoints at all (support reads chats only
/// through a case, later). Messages go out live at once; their notifications follow through the outbox.
/// </summary>
public sealed partial class ChatService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    BookingParties parties,
    BookingLookups lookups,
    FileService files,
    OutboxWriter outbox,
    IRealtimePublisher live,
    ILogger<ChatService> logger)
{
    public const int MessagesPerMinute = 60;
    public const int PreviewLength = 80;
    public const int DefaultMessageLimit = 30;
    public const string ChatNotOpen = "CHAT_NOT_OPEN";
    public const string ChatReadOnly = "CHAT_READ_ONLY";
    public const string AlreadyReported = "ALREADY_REPORTED";
    public const string SideCustomer = "Customer";
    public const string SideProvider = "Provider";

    // ---------- threads ----------

    /// <summary>GET /messages/threads — newest activity first; <paramref name="side"/> limits it to one side.</summary>
    public async Task<ChatThreadPage> ThreadsAsync(string? side, string? cursorText, int? limit, string language,
        CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        var cursor = ListCursor.Decode(cursorText);
        var take = ListCursor.Limit(limit ?? ListCursor.DefaultLimit);
        var customerSide = side is null || side.Equals(SideCustomer, StringComparison.OrdinalIgnoreCase);
        var providerSide = side is null || side.Equals(SideProvider, StringComparison.OrdinalIgnoreCase);

        var bookings = db.Set<Booking>().AsNoTracking();
        var mine = bookings.Where(b =>
            (customerSide && b.CustomerUserId == userId)
            || (providerSide && (
                db.Set<Provider>().Any(p => p.Id == b.ProviderId && p.Type == ProviderType.Individual && p.OwnerUserId == userId)
                || db.Set<CompanyMember>().Any(m => m.CompanyProviderId == b.ProviderId && m.UserId == userId
                                                    && m.Status == MemberStatus.Active && m.MemberRole == MemberRole.CompanyAdmin)
                || db.Set<BookingAssignment>().Any(a => a.BookingId == b.Id && a.MemberUserId == userId
                                                        && (a.IsActive || a.EndReason != AssignmentEndReason.Reassigned)))));

        var query = from c in db.Set<Conversation>().AsNoTracking()
                    join b in mine on c.BookingId equals b.Id
                    let lastId = db.Set<ChatMessage>().Where(m => m.ConversationId == c.Id).Max(m => (long?)m.Id)
                    where lastId != null
                    select new { Conversation = c, Booking = b, LastId = lastId!.Value };
        if (cursor is not null)
        {
            query = query.Where(x => x.LastId < cursor.LastId);
        }

        var rows = await query.OrderByDescending(x => x.LastId).Take(take + 1).ToListAsync(ct).ConfigureAwait(false);
        string? nextCursor = null;
        if (rows.Count > take)
        {
            rows.RemoveAt(take);
            nextCursor = new ListCursor(null, rows[^1].LastId).Encode();
        }

        var lastIds = rows.Select(r => r.LastId).ToList();
        var lastMessages = await db.Set<ChatMessage>().AsNoTracking().Where(m => lastIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, ct).ConfigureAwait(false);
        var conversationIds = rows.Select(r => r.Conversation.Id).ToList();
        var pointers = await db.Set<ConversationMember>().AsNoTracking()
            .Where(m => conversationIds.Contains(m.ConversationId) && m.UserId == userId)
            .ToDictionaryAsync(m => m.ConversationId, m => m.LastReadMessageId ?? 0, ct).ConfigureAwait(false);
        var services = await lookups.ServicesAsync(rows.Select(r => r.Booking.ServiceId), language, ct)
            .ConfigureAwait(false);
        var now = clock.UtcNow.UtcDateTime;

        var items = new List<ChatThread>();
        foreach (var row in rows)
        {
            var booking = row.Booking;
            var readUpTo = pointers.GetValueOrDefault(row.Conversation.Id);
            var unread = await db.Set<ChatMessage>().CountAsync(m => m.ConversationId == row.Conversation.Id
                                                                     && m.Id > readUpTo && m.SenderUserId != userId, ct)
                .ConfigureAwait(false);
            var last = lastMessages[row.LastId];
            var isCustomer = booking.CustomerUserId == userId && customerSide;
            var name = isCustomer
                ? await ProviderNameAsync(booking, ct).ConfigureAwait(false)
                : await CustomerFirstNameAsync(booking.CustomerUserId, ct).ConfigureAwait(false);
            items.Add(new ChatThread(booking.PublicId, booking.BookingNumber, isCustomer ? SideCustomer : SideProvider,
                new ChatCounterpart(name), new ChatServiceRef(services[booking.ServiceId].Name), booking.SlotStart,
                new ChatLastMessage(Preview(last.Body), last.FileId is not null, last.CreatedAt, last.SenderUserId == userId),
                unread, ChatRules.StateOf(booking, now)));
        }

        return new ChatThreadPage(items, nextCursor);
    }

    // ---------- messages ----------

    /// <summary>
    /// GET /bookings/{id}/messages — newest first, <paramref name="cursorText"/> pages to older ones;
    /// <paramref name="afterMessageId"/> gives only the newer ones (catching up after a live event).
    /// </summary>
    public async Task<ChatMessagePage> MessagesAsync(Guid bookingId, string? cursorText, int? limit,
        Guid? afterMessageId, CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        var booking = await FindBookingAsync(bookingId, userId, ct).ConfigureAwait(false);
        var state = ChatRules.StateOf(booking, clock.UtcNow.UtcDateTime);
        var readOnlyFrom = ChatRules.ReadOnlyFrom(booking);
        var conversation = await db.Set<Conversation>().AsNoTracking().FirstOrDefaultAsync(c => c.BookingId == booking.Id, ct)
            .ConfigureAwait(false);
        var counterpart = new ChatCounterpart(booking.CustomerUserId == userId
            ? await ProviderNameAsync(booking, ct).ConfigureAwait(false)
            : await CustomerFirstNameAsync(booking.CustomerUserId, ct).ConfigureAwait(false));
        if (conversation is null)
        {
            return new ChatMessagePage([], null, state, null, null, readOnlyFrom, booking.BookingNumber, counterpart);
        }

        var take = ListCursor.Limit(limit ?? DefaultMessageLimit);
        var query = db.Set<ChatMessage>().AsNoTracking().Where(m => m.ConversationId == conversation.Id);
        if (afterMessageId is { } after)
        {
            var afterId = await query.Where(m => m.PublicId == after).Select(m => (long?)m.Id)
                .FirstOrDefaultAsync(ct).ConfigureAwait(false)
                ?? throw FieldErrors.Invalid("afterMessageId", "INVALID_VALUE", "That message is not in this chat.");
            query = query.Where(m => m.Id > afterId);
            take = ListCursor.MaxLimit;
        }
        else if (ListCursor.Decode(cursorText) is { } cursor)
        {
            query = query.Where(m => m.Id < cursor.LastId);
        }

        var rows = await query.OrderByDescending(m => m.Id).Take(take + 1).ToListAsync(ct).ConfigureAwait(false);
        string? nextCursor = null;
        if (rows.Count > take)
        {
            rows.RemoveAt(take);
            nextCursor = afterMessageId is null ? new ListCursor(null, rows[^1].Id).Encode() : null;
        }

        var members = await db.Set<ConversationMember>().AsNoTracking()
            .Where(m => m.ConversationId == conversation.Id && m.LastReadMessageId != null).ToListAsync(ct)
            .ConfigureAwait(false);
        var myRead = members.FirstOrDefault(m => m.UserId == userId)?.LastReadMessageId;
        var iAmCustomer = booking.CustomerUserId == userId;
        var othersRead = members
            .Where(m => m.UserId != userId && (m.UserId == booking.CustomerUserId) != iAmCustomer)
            .Max(m => m.LastReadMessageId);
        var pointerIds = new[] { myRead, othersRead }.Where(id => id is not null).Select(id => id!.Value).ToList();
        var publicIds = await db.Set<ChatMessage>().AsNoTracking().Where(m => pointerIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, m => m.PublicId, ct).ConfigureAwait(false);

        return new ChatMessagePage(await ViewsAsync(rows, booking, userId, ct).ConfigureAwait(false), nextCursor, state,
            myRead is { } r ? publicIds.GetValueOrDefault(r) : null,
            othersRead is { } o ? publicIds.GetValueOrDefault(o) : null,
            readOnlyFrom, booking.BookingNumber, counterpart);
    }

    /// <summary>
    /// POST /bookings/{id}/messages. The same <c>clientMessageId</c> again returns the first message
    /// (Created false) instead of making a second one.
    /// </summary>
    public async Task<(ChatMessageView Message, bool Created)> SendAsync(Guid bookingId, SendChatMessageRequest input,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var userId = currentUser.RequireUserId();
        var booking = await FindBookingAsync(bookingId, userId, ct).ConfigureAwait(false);

        var earlier = await db.Set<ChatMessage>().AsNoTracking()
            .FirstOrDefaultAsync(m => m.SenderUserId == userId && m.ClientMessageId == input.ClientMessageId, ct)
            .ConfigureAwait(false);
        if (earlier is not null)
        {
            var sameChat = await db.Set<Conversation>().AnyAsync(c => c.Id == earlier.ConversationId && c.BookingId == booking.Id, ct)
                .ConfigureAwait(false);
            if (!sameChat)
            {
                throw FieldErrors.Invalid("clientMessageId", "INVALID_VALUE", "That message id was already used.");
            }

            return ((await ViewsAsync([earlier], booking, userId, ct).ConfigureAwait(false))[0], false);
        }

        var now = clock.UtcNow.UtcDateTime;
        switch (ChatRules.StateOf(booking, now))
        {
            case ChatRules.NotOpen:
                throw new AppException(ErrorKind.Conflict, ChatNotOpen, "The chat opens when the provider accepts the booking.");
            case ChatRules.ReadOnly:
                throw new AppException(ErrorKind.Conflict, ChatReadOnly, "This chat is closed. You can still read the messages.");
        }

        var lastMinute = now.AddMinutes(-1);
        if (await db.Set<ChatMessage>().CountAsync(m => m.SenderUserId == userId && m.CreatedAt > lastMinute, ct)
                .ConfigureAwait(false) >= MessagesPerMinute)
        {
            throw new AppException(ErrorKind.RateLimited, "RATE_LIMITED", "You are sending messages too fast. Please wait a moment.");
        }

        ChatMessage message = null!;
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async attemptToken =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(attemptToken).ConfigureAwait(false);
            var conversation = await ConversationForAsync(booking.Id, attemptToken).ConfigureAwait(false);
            long? fileId = null;
            if (input.UploadId is { } uploadId)
            {
                var photo = await files.ClaimUploadAsync(uploadId, FilePurpose.ChatPhoto, userId, null, "uploadId",
                    attemptToken).ConfigureAwait(false);
                if (await db.Set<ChatMessage>().AnyAsync(m => m.FileId == photo.Id, attemptToken).ConfigureAwait(false))
                {
                    throw FieldErrors.Invalid("uploadId", FileService.UploadInvalid, "That photo was already sent.");
                }

                fileId = photo.Id;
            }

            message = new ChatMessage
            {
                ConversationId = conversation.Id,
                SenderUserId = userId,
                Body = string.IsNullOrWhiteSpace(input.Body) ? null : input.Body.Trim(),
                FileId = fileId,
                ClientMessageId = input.ClientMessageId,
            };
            db.Set<ChatMessage>().Add(message);
            await db.SaveChangesAsync(attemptToken).ConfigureAwait(false);

            // Your own message counts as read by you.
            await MoveReadPointerAsync(conversation.Id, booking, userId, message.Id, attemptToken).ConfigureAwait(false);
            outbox.Add("message.created", new { bookingId = booking.PublicId, messageId = message.PublicId },
                $"message.created:{message.PublicId}");
            await db.SaveChangesAsync(attemptToken).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(attemptToken).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);

        await TellLiveAsync(booking, "MessageCreated", new { bookingId = booking.PublicId, messageId = message.PublicId },
            ct).ConfigureAwait(false);
        return ((await ViewsAsync([message], booking, userId, ct).ConfigureAwait(false))[0], true);
    }

    /// <summary>
    /// POST /bookings/{id}/messages/read — moves the caller's pointer forward (never back) and marks their chat
    /// notifications for this booking read.
    /// </summary>
    public async Task MarkReadAsync(Guid bookingId, MarkChatReadRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var userId = currentUser.RequireUserId();
        var booking = await FindBookingAsync(bookingId, userId, ct).ConfigureAwait(false);
        var found = await (from m in db.Set<ChatMessage>().AsNoTracking()
                           join c in db.Set<Conversation>().AsNoTracking() on m.ConversationId equals c.Id
                           where m.PublicId == input.LastReadMessageId && c.BookingId == booking.Id
                           select new { m.Id, m.ConversationId }).FirstOrDefaultAsync(ct).ConfigureAwait(false)
                    ?? throw FieldErrors.Invalid("lastReadMessageId", "INVALID_VALUE", "That message is not in this chat.");

        var moved = await MoveReadPointerAsync(found.ConversationId, booking, userId, found.Id, ct).ConfigureAwait(false);
        var now = clock.UtcNow.UtcDateTime;
        await db.Set<Notification>()
            .Where(n => n.UserId == userId && n.BookingId == booking.Id && n.Type == ChatNotifications.Type && n.ReadAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, now).SetProperty(n => n.UpdatedAt, now)
                .SetProperty(n => n.UpdatedByUserId, userId), ct).ConfigureAwait(false);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        if (moved)
        {
            var readerRole = booking.CustomerUserId == userId ? SideCustomer : SideProvider;
            await TellLiveAsync(booking, "MessagesRead",
                new { bookingId = booking.PublicId, readerRole, lastReadMessageId = input.LastReadMessageId }, ct)
                .ConfigureAwait(false);
        }

        await SafelyAsync(async () =>
        {
            var me = await db.Set<User>().AsNoTracking().Where(u => u.Id == userId).Select(u => u.PublicId)
                .FirstAsync(ct).ConfigureAwait(false);
            await live.SendAsync(null, [me], "NotificationsRead", new { bookingId = booking.PublicId }, ct)
                .ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    /// <summary>POST /messages/{id}/report — once per message, never one's own; the message stays as it was.</summary>
    public async Task<ChatMessageReported> ReportAsync(Guid messageId, ReportChatMessageRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var userId = currentUser.RequireUserId();
        var message = await db.Set<ChatMessage>().FirstOrDefaultAsync(m => m.PublicId == messageId, ct).ConfigureAwait(false)
                      ?? throw AppException.NotFound();
        var booking = await (from c in db.Set<Conversation>().AsNoTracking()
                             join b in db.Set<Booking>().AsNoTracking() on c.BookingId equals b.Id
                             where c.Id == message.ConversationId
                             select b).FirstAsync(ct).ConfigureAwait(false);
        await EnsurePartyAsync(booking, userId, ct).ConfigureAwait(false);
        if (message.SenderUserId == userId)
        {
            throw FieldErrors.Invalid("messageId", "INVALID_VALUE", "You can't report your own message.");
        }

        if (message.ReportedAt is not null)
        {
            throw new AppException(ErrorKind.Conflict, AlreadyReported, "This message has already been reported.");
        }

        var reason = await db.Set<ReasonCode>().AsNoTracking()
            .FirstOrDefaultAsync(r => r.ListCode == ReasonLists.MessageReport && r.Code == input.ReasonCode && r.IsActive, ct)
            .ConfigureAwait(false)
            ?? throw FieldErrors.Invalid("reasonCode", "INVALID_VALUE", "Please choose a reason from the list.");
        var note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim();
        if (reason.RequiresText && note is null)
        {
            throw FieldErrors.Invalid("note", "REQUIRED", "Please say what is wrong.");
        }

        var now = clock.UtcNow.UtcDateTime;
        message.ReportedAt = now;
        message.ReportedByUserId = userId;
        message.ReportReasonCodeId = reason.Id;
        message.ReportNote = note;
        // For the support team's review queue (Phase 10); nobody is notified.
        outbox.Add("message.reported", new { bookingId = booking.PublicId, messageId = message.PublicId, reason = reason.Code },
            $"message.reported:{message.PublicId}");
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return new ChatMessageReported(message.PublicId, now);
    }

    /// <summary>GET /messages/report-reasons — the reasons offered when reporting a message.</summary>
    public async Task<IReadOnlyList<ChatReportReason>> ReportReasonsAsync(string language, CancellationToken ct)
    {
        var rows = await db.Set<ReasonCode>().AsNoTracking()
            .Where(r => r.ListCode == ReasonLists.MessageReport && r.IsActive)
            .OrderBy(r => r.SortOrder).ThenBy(r => r.Id).ToListAsync(ct).ConfigureAwait(false);
        return rows.Select(r => new ChatReportReason(r.Code, LocalText.Pick(language, r.LabelEn, r.LabelNe) ?? r.Code,
            r.RequiresText)).ToList();
    }

    // ---------- helpers ----------

    private async Task<Booking> FindBookingAsync(Guid bookingId, long userId, CancellationToken ct)
    {
        var booking = await db.Set<Booking>().AsNoTracking().FirstOrDefaultAsync(b => b.PublicId == bookingId, ct)
                          .ConfigureAwait(false)
                      ?? throw AppException.NotFound();
        await EnsurePartyAsync(booking, userId, ct).ConfigureAwait(false);
        return booking;
    }

    private async Task EnsurePartyAsync(Booking booking, long userId, CancellationToken ct)
    {
        if (!(await parties.PeopleAsync(booking.Id, ct).ConfigureAwait(false)).Contains(userId))
        {
            throw AppException.NotFound();
        }
    }

    /// <summary>The booking's conversation, made now if this is its first message.</summary>
    private async Task<Conversation> ConversationForAsync(long bookingId, CancellationToken ct)
    {
        var conversation = await db.Set<Conversation>().FirstOrDefaultAsync(c => c.BookingId == bookingId, ct)
            .ConfigureAwait(false);
        if (conversation is not null)
        {
            return conversation;
        }

        conversation = new Conversation { BookingId = bookingId };
        db.Set<Conversation>().Add(conversation);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return conversation;
    }

    /// <summary>Moves this person's read pointer forward; false when it was already there or further.</summary>
    private async Task<bool> MoveReadPointerAsync(long conversationId, Booking booking, long userId, long messageId,
        CancellationToken ct)
    {
        var member = await db.Set<ConversationMember>()
            .FirstOrDefaultAsync(m => m.ConversationId == conversationId && m.UserId == userId, ct).ConfigureAwait(false);
        if (member is null)
        {
            db.Set<ConversationMember>().Add(new ConversationMember
            {
                ConversationId = conversationId,
                UserId = userId,
                MemberRole = await RoleOfAsync(booking, userId, ct).ConfigureAwait(false),
                LastReadMessageId = messageId,
            });
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            return true;
        }

        if (member.LastReadMessageId >= messageId)
        {
            return false;
        }

        member.LastReadMessageId = messageId;
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return true;
    }

    private async Task<ChatMemberRole> RoleOfAsync(Booking booking, long userId, CancellationToken ct)
    {
        if (booking.CustomerUserId == userId)
        {
            return ChatMemberRole.Customer;
        }

        var provider = await db.Set<Provider>().AsNoTracking().Where(p => p.Id == booking.ProviderId)
            .Select(p => new { p.Type, p.OwnerUserId }).FirstAsync(ct).ConfigureAwait(false);
        if (provider.Type == ProviderType.Individual)
        {
            return ChatMemberRole.Provider;
        }

        var isAdmin = await db.Set<CompanyMember>().AnyAsync(m => m.CompanyProviderId == booking.ProviderId
                                                                  && m.UserId == userId
                                                                  && m.MemberRole == MemberRole.CompanyAdmin, ct)
            .ConfigureAwait(false);
        return isAdmin ? ChatMemberRole.CompanyAdmin : ChatMemberRole.Member;
    }

    private async Task<List<ChatMessageView>> ViewsAsync(IReadOnlyList<ChatMessage> messages, Booking booking,
        long userId, CancellationToken ct)
    {
        var fileIds = messages.Where(m => m.FileId != null).Select(m => m.FileId!.Value).ToList();
        var stored = fileIds.Count == 0
            ? []
            : await db.Set<StoredFile>().AsNoTracking()
                .Where(f => fileIds.Contains(f.Id) && f.DeletedAt == null && f.ScanStatus == FileScanStatus.Clean)
                .ToDictionaryAsync(f => f.Id, ct).ConfigureAwait(false);
        return messages.Select(m =>
        {
            ChatPhoto? photo = null;
            if (m.FileId is { } fileId && stored.TryGetValue(fileId, out var file))
            {
                var link = files.Link(file);
                photo = new ChatPhoto(link.FileId, link.Url, link.ExpiresAtUtc);
            }

            return new ChatMessageView(m.PublicId, m.ClientMessageId,
                m.SenderUserId == booking.CustomerUserId ? SideCustomer : SideProvider, m.SenderUserId == userId,
                m.Body, photo, m.CreatedAt, m.ReportedByUserId == userId);
        }).ToList();
    }

    /// <summary>
    /// The provider as the customer sees them: an individual's display name, or "{member first name} · {company}" while a
    /// member has the job (the company name before that).
    /// </summary>
    private async Task<string> ProviderNameAsync(Booking booking, CancellationToken ct)
    {
        var provider = await db.Set<Provider>().AsNoTracking().Where(p => p.Id == booking.ProviderId)
            .Select(p => new { p.Type, p.DisplayName }).FirstAsync(ct).ConfigureAwait(false);
        if (provider.Type == ProviderType.Individual)
        {
            return provider.DisplayName;
        }

        var member = await (from a in db.Set<BookingAssignment>().AsNoTracking()
                            join u in db.Set<User>().AsNoTracking() on a.MemberUserId equals u.Id
                            where a.BookingId == booking.Id && (a.IsActive || a.EndReason != AssignmentEndReason.Reassigned)
                            orderby a.IsActive descending, a.Id descending
                            select u.FullName).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        return member is null ? provider.DisplayName : $"{FirstName(member)} · {provider.DisplayName}";
    }

    private async Task<string> CustomerFirstNameAsync(long customerUserId, CancellationToken ct) =>
        FirstName(await db.Set<User>().AsNoTracking().Where(u => u.Id == customerUserId).Select(u => u.FullName)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false));

    private static string FirstName(string? fullName) =>
        string.IsNullOrWhiteSpace(fullName) ? "" : fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];

    private static string Preview(string? body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return "";
        }

        var oneLine = string.Join(' ', body.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return oneLine.Length <= PreviewLength ? oneLine : oneLine[..(PreviewLength - 1)] + "…";
    }

    /// <summary>To everyone watching the booking and every open screen of its parties; a failure never undoes the send.</summary>
    private Task TellLiveAsync(Booking booking, string eventName, object payload, CancellationToken ct) =>
        SafelyAsync(async () =>
        {
            var people = (await parties.PeopleAsync(booking.Id, ct).ConfigureAwait(false)).ToList();
            var publicIds = await db.Set<User>().AsNoTracking().Where(u => people.Contains(u.Id)).Select(u => u.PublicId)
                .ToListAsync(ct).ConfigureAwait(false);
            await live.SendAsync(booking.PublicId, publicIds, eventName, payload, ct).ConfigureAwait(false);
        });

    private async Task SafelyAsync(Func<Task> send)
    {
        try
        {
            await send().ConfigureAwait(false);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            LogLiveFailed(error);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "A live chat update could not be sent; screens catch up on their next refresh")]
    private partial void LogLiveFailed(Exception error);
}
