using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Communication;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Quotes;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Application.Realtime;

/// <summary>
/// The live updates (API §13.2) for one outbox event and the notifications it made. Payloads hold ids and status only —
/// never names, phones, addresses, amounts, codes or message text. Unlike notifications, the person who made the
/// change gets them too (their other open screens refresh). Sending again after a retry is harmless: a screen just
/// reloads.
/// </summary>
public sealed class LiveEvents(IAppDbContext db, BookingParties parties, IRealtimePublisher publisher, IClock clock)
{
    public async Task PublishAsync(OutboxMessage message, IReadOnlyList<Notification> notifications,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(notifications);
        using var json = JsonDocument.Parse(message.PayloadJson);
        var payload = json.RootElement;
        var type = message.MessageType;

        if (type == "booking.code-issued")
        {
            await CodeIssuedAsync(payload, ct).ConfigureAwait(false);
        }
        else if (type.StartsWith("booking.", StringComparison.Ordinal) && type != "booking.assignment-overdue")
        {
            await BookingEventAsync(message, payload, ct).ConfigureAwait(false);
        }
        else if (type.StartsWith("job-request.", StringComparison.Ordinal))
        {
            await JobRequestEventAsync(type, payload, ct).ConfigureAwait(false);
        }
        else if (type.StartsWith("quote.", StringComparison.Ordinal))
        {
            await QuoteEventAsync(type, payload, ct).ConfigureAwait(false);
        }
        else if (type.StartsWith("inspection-offer.", StringComparison.Ordinal))
        {
            await OfferEventAsync(type, payload, ct).ConfigureAwait(false);
        }
        else if (type == "extra-work.flagged" && await BookingAsync(payload, ct).ConfigureAwait(false) is { } flagged)
        {
            await ToUsersAsync(await parties.ProviderAdminsAsync(flagged.ProviderId, ct).ConfigureAwait(false),
                "ExtraWorkFlagged", new { bookingId = flagged.PublicId, flagId = GuidOf(payload, "flagId") }, ct)
                .ConfigureAwait(false);
        }
        else if (type == "review.received" && await BookingAsync(payload, ct).ConfigureAwait(false) is { } reviewed)
        {
            var people = await parties.PeopleAsync(reviewed.Id, ct).ConfigureAwait(false);
            people.Remove(reviewed.CustomerUserId);
            await ToUsersAsync(people, "ReviewReceived",
                new { reviewId = GuidOf(payload, "reviewId"), bookingId = reviewed.PublicId }, ct).ConfigureAwait(false);
        }
        else if (type is "case.created" or "case.message" or "case.updated")
        {
            await CaseEventAsync(message, payload, ct).ConfigureAwait(false);
        }

        foreach (var notification in notifications)
        {
            var bookingId = notification.BookingId is { } b
                ? await db.Set<Booking>().AsNoTracking().Where(x => x.Id == b).Select(x => (Guid?)x.PublicId)
                    .FirstOrDefaultAsync(ct).ConfigureAwait(false)
                : null;
            var caseId = notification.CaseId is { } c
                ? await db.Set<SupportCase>().AsNoTracking().Where(x => x.Id == c).Select(x => (Guid?)x.PublicId)
                    .FirstOrDefaultAsync(ct).ConfigureAwait(false)
                : null;
            await ToUsersAsync([notification.UserId], "NotificationCreated",
                new { notificationId = notification.PublicId, notification.Type, bookingId, caseId }, ct)
                .ConfigureAwait(false);
        }
    }

    private async Task BookingEventAsync(OutboxMessage message, JsonElement payload, CancellationToken ct)
    {
        if (await BookingAsync(payload, ct).ConfigureAwait(false) is not { } booking)
        {
            return;
        }

        var people = await parties.PeopleAsync(booking.Id, ct).ConfigureAwait(false);
        var action = StringOf(payload, "action");
        if (message.MessageType == "booking.member-assigned")
        {
            var member = LongOf(payload, "memberUserId");
            var previous = LongOf(payload, "previousMemberUserId");
            var memberPublicId = member is { } m ? await PublicIdAsync(m, ct).ConfigureAwait(false) : null;
            if (previous is { } p)
            {
                people.Add(p); // told once that it's gone, then removed from the booking's live group
                if (await PublicIdAsync(p, ct).ConfigureAwait(false) is { } previousPublicId)
                {
                    await publisher.RemoveFromBookingAsync(previousPublicId, booking.PublicId, ct).ConfigureAwait(false);
                }
            }

            var change = new
            {
                bookingId = booking.PublicId, memberUserId = memberPublicId,
                change = previous is null ? "Assigned" : "Reassigned",
            };
            await SendAsync(booking.PublicId, people, "BookingAssignmentChanged", change, ct).ConfigureAwait(false);
            return;
        }

        var changed = new
        {
            bookingId = booking.PublicId,
            status = StringOf(payload, "status") ?? booking.Status.ToString(),
            previousStatus = StringOf(payload, "previousStatus"),
            action,
            occurredAtUtc = message.CreatedAt,
        };
        await SendAsync(booking.PublicId, people, "BookingStatusChanged", changed, ct).ConfigureAwait(false);

        // The chat opens on acceptance and turns read-only on cancellation (API §9.0).
        if (message.MessageType is "booking.accepted" or "booking.cancelled" or "booking.completed")
        {
            await SendAsync(booking.PublicId, people, "ChatStateChanged", new
            {
                bookingId = booking.PublicId, chatState = Chat.ChatRules.StateOf(booking, clock.UtcNow.UtcDateTime),
            }, ct).ConfigureAwait(false);
        }

        // The provider's inbox: a new request arrives, or leaves when answered, expired or cancelled.
        var admins = await parties.ProviderAdminsAsync(booking.ProviderId, ct).ConfigureAwait(false);
        var inboxItem = new { kind = "booking", id = booking.PublicId };
        if (message.MessageType == "booking.requested")
        {
            await ToUsersAsync(admins, "InboxItemAdded", inboxItem, ct).ConfigureAwait(false);
        }
        else if (StringOf(payload, "previousStatus") == nameof(BookingStatus.Requested)
                 && InboxReason(message.MessageType) is { } reason)
        {
            await ToUsersAsync(admins, "InboxItemRemoved", new { inboxItem.kind, inboxItem.id, reason }, ct)
                .ConfigureAwait(false);
        }
    }

    /// <summary>The customer's screen shows the new arrival / completion code. Never the provider side, never the code.</summary>
    private async Task CodeIssuedAsync(JsonElement payload, CancellationToken ct)
    {
        if (await BookingAsync(payload, ct).ConfigureAwait(false) is not { } booking)
        {
            return;
        }

        var purpose = StringOf(payload, "purpose")?.ToLowerInvariant();
        var expiresAtUtc = payload.TryGetProperty("expiresAtUtc", out var e) && e.TryGetDateTime(out var at) ? at : (DateTime?)null;
        await ToUsersAsync([booking.CustomerUserId], "OtpIssued",
            new { bookingId = booking.PublicId, purpose, expiresAtUtc }, ct).ConfigureAwait(false);
    }

    private static string? InboxReason(string type) => type switch
    {
        "booking.accepted" or "booking.member-assigned" => "Taken",
        "booking.rejected" => "Declined",
        "booking.expired" => "Expired",
        "booking.cancelled" => "Cancelled",
        _ => null,
    };

    private async Task JobRequestEventAsync(string type, JsonElement payload, CancellationToken ct)
    {
        if (GuidOf(payload, "jobRequestId") is not { } requestId)
        {
            return;
        }

        var request = await db.Set<JobRequest>().AsNoTracking().Where(r => r.PublicId == requestId)
            .Select(r => new { r.Id, r.CustomerUserId, r.Status }).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (request is null)
        {
            return;
        }

        var item = new { kind = "jobRequest", id = requestId };
        var providers = await RequestProvidersAsync(request.Id, ct).ConfigureAwait(false);
        switch (type)
        {
            case "job-request.new":
                await ToUsersAsync(providers, "InboxItemAdded", item, ct).ConfigureAwait(false);
                return;
            case "job-request.cancelled" or "job-request.expired":
                await ToUsersAsync(providers, "InboxItemRemoved",
                    new { item.kind, item.id, reason = type == "job-request.expired" ? "Expired" : "Cancelled" }, ct)
                    .ConfigureAwait(false);
                break;
        }

        await ToUsersAsync([request.CustomerUserId], "JobRequestUpdated",
            new { jobRequestId = requestId, status = request.Status.ToString() }, ct).ConfigureAwait(false);
    }

    private async Task QuoteEventAsync(string type, JsonElement payload, CancellationToken ct)
    {
        if (GuidOf(payload, "quoteId") is not { } quoteId)
        {
            return;
        }

        var quote = await db.Set<Quote>().AsNoTracking().Where(q => q.PublicId == quoteId)
            .Select(q => new { q.ProviderId, q.BookingId, q.JobRequestId, q.CurrentVersionNo })
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (quote is null)
        {
            return;
        }

        var booking = quote.BookingId is { } b
            ? await db.Set<Booking>().AsNoTracking().Where(x => x.Id == b)
                .Select(x => new { x.Id, x.PublicId, x.CustomerUserId }).FirstOrDefaultAsync(ct).ConfigureAwait(false)
            : null;
        var request = quote.JobRequestId is { } r
            ? await db.Set<JobRequest>().AsNoTracking().Where(x => x.Id == r)
                .Select(x => new { x.PublicId, x.CustomerUserId }).FirstOrDefaultAsync(ct).ConfigureAwait(false)
            : null;
        var versionNo = LongOf(payload, "versionNo") ?? quote.CurrentVersionNo;
        var customer = booking?.CustomerUserId ?? request?.CustomerUserId;
        var people = booking is null ? [] : await parties.PeopleAsync(booking.Id, ct).ConfigureAwait(false);

        if (type is "quote.received" or "quote.revised" or "quote.extra-work")
        {
            var submitted = new { quoteId, versionNo, jobRequestId = request?.PublicId, bookingId = booking?.PublicId };
            await SendAsync(booking?.PublicId, customer is { } c ? [c] : [], "QuoteVersionSubmitted", submitted, ct)
                .ConfigureAwait(false);
            return;
        }

        var status = type switch
        {
            "quote.approved" => "Approved",
            "quote.rejected" => "Rejected",
            "quote.withdrawn" => "Withdrawn",
            _ => null,
        };
        if (status is null)
        {
            return;
        }

        var statusChanged = new { quoteId, versionNo, status, bookingId = booking?.PublicId };
        if (booking is not null)
        {
            await SendAsync(booking.PublicId, people, "QuoteVersionStatusChanged", statusChanged, ct)
                .ConfigureAwait(false);
            return;
        }

        var providerSide = await parties.ProviderAdminsAsync(quote.ProviderId, ct).ConfigureAwait(false);
        if (customer is { } requester)
        {
            providerSide.Add(requester);
        }

        await ToUsersAsync(providerSide, "QuoteVersionStatusChanged", statusChanged, ct).ConfigureAwait(false);
    }

    private async Task OfferEventAsync(string type, JsonElement payload, CancellationToken ct)
    {
        if (GuidOf(payload, "jobRequestId") is not { } requestId)
        {
            return;
        }

        var customer = await db.Set<JobRequest>().AsNoTracking().Where(r => r.PublicId == requestId)
            .Select(r => (long?)r.CustomerUserId).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (customer is not { } c)
        {
            return;
        }

        if (type == "inspection-offer.received")
        {
            await ToUsersAsync([c], "InspectionOfferSubmitted",
                new { jobRequestId = requestId, offerId = GuidOf(payload, "offerId") }, ct).ConfigureAwait(false);
        }
        else
        {
            var status = await db.Set<JobRequest>().AsNoTracking().Where(r => r.PublicId == requestId)
                .Select(r => r.Status).FirstAsync(ct).ConfigureAwait(false);
            await ToUsersAsync([c], "JobRequestUpdated", new { jobRequestId = requestId, status = status.ToString() }, ct)
                .ConfigureAwait(false);
        }
    }

    private async Task CaseEventAsync(OutboxMessage message, JsonElement payload, CancellationToken ct)
    {
        if (GuidOf(payload, "caseId") is not { } caseId)
        {
            return;
        }

        var supportCase = await db.Set<SupportCase>().AsNoTracking().FirstOrDefaultAsync(c => c.PublicId == caseId, ct)
            .ConfigureAwait(false);
        if (supportCase is null)
        {
            return;
        }

        // The person who opened it, and the other side of its booking (FR-DSP-014).
        var people = new HashSet<long>();
        if (supportCase.RaisedByUserId is { } raiser)
        {
            people.Add(raiser);
        }

        if (supportCase.BookingId is { } bookingId)
        {
            people.UnionWith(await parties.PeopleAsync(bookingId, ct).ConfigureAwait(false));
        }

        if (message.MessageType is "case.created" or "case.updated")
        {
            await ToUsersAsync(people, "CaseUpdated", new { caseId, status = supportCase.Status.ToString() }, ct)
                .ConfigureAwait(false);
            return;
        }

        var messageId = Guid.TryParse(message.IdempotencyKey.Split(':').LastOrDefault(), out var id) ? id : Guid.Empty;
        var caseMessage = await db.Set<CaseMessage>().AsNoTracking().Where(m => m.PublicId == messageId)
            .Select(m => new { m.AuthorUserId, m.Visibility }).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (caseMessage is null || caseMessage.Visibility != CaseMessageVisibility.Parties)
        {
            return; // staff-only notes are not announced
        }

        if (caseMessage.AuthorUserId is { } author)
        {
            people.Remove(author);
        }

        await ToUsersAsync(people, "CaseMessageCreated", new { caseId, messageId }, ct).ConfigureAwait(false);
    }

    private async Task<List<long>> RequestProvidersAsync(long requestId, CancellationToken ct)
    {
        var providers = await db.Set<JobRequestRecipient>().AsNoTracking().Where(r => r.JobRequestId == requestId)
            .Select(r => r.ProviderId).ToListAsync(ct).ConfigureAwait(false);
        var people = new List<long>();
        foreach (var provider in providers)
        {
            people.AddRange(await parties.ProviderAdminsAsync(provider, ct).ConfigureAwait(false));
        }

        return people;
    }

    private Task ToUsersAsync(IEnumerable<long> userIds, string eventName, object payload, CancellationToken ct) =>
        SendAsync(null, userIds, eventName, payload, ct);

    /// <summary>To the booking's watchers (when given) and these people, each open connection once.</summary>
    private async Task SendAsync(Guid? bookingPublicId, IEnumerable<long> userIds, string eventName, object payload,
        CancellationToken ct)
    {
        var ids = userIds.Distinct().ToList();
        var publicIds = ids.Count == 0
            ? []
            : await db.Set<User>().AsNoTracking().Where(u => ids.Contains(u.Id)).Select(u => u.PublicId)
                .ToListAsync(ct).ConfigureAwait(false);
        if (bookingPublicId is null && publicIds.Count == 0)
        {
            return;
        }

        await publisher.SendAsync(bookingPublicId, publicIds, eventName, payload, ct).ConfigureAwait(false);
    }

    private async Task<Guid?> PublicIdAsync(long userId, CancellationToken ct) =>
        await db.Set<User>().AsNoTracking().Where(u => u.Id == userId).Select(u => (Guid?)u.PublicId)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);

    private async Task<Booking?> BookingAsync(JsonElement payload, CancellationToken ct) =>
        GuidOf(payload, "bookingId") is { } id
            ? await db.Set<Booking>().AsNoTracking().FirstOrDefaultAsync(b => b.PublicId == id, ct).ConfigureAwait(false)
            : null;

    private static Guid? GuidOf(JsonElement payload, string name) =>
        payload.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
        && Guid.TryParse(value.GetString(), out var id) ? id : null;

    private static string? StringOf(JsonElement payload, string name) =>
        payload.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static long? LongOf(JsonElement payload, string name) =>
        payload.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
        && value.TryGetInt64(out var number) ? number : null;
}
