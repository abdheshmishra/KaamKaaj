using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Core.Communication;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Notifications;

/// <summary>
/// Works through com.OutboxMessages (FR-NOT-003, D-096). For each due event: claim it, write its notifications (once —
/// a retry finds them already there), send the push for each one not yet delivered, then mark the event sent. A
/// live updates for open screens go out last (D-097). A
/// failure leaves the event to be tried again later, with growing waits; after the last try it is marked Dead.
/// The business change itself was saved long before, so a retry never repeats it.
/// </summary>
public sealed partial class OutboxProcessor(
    IAppDbContext db,
    IClock clock,
    NotificationPlanner planner,
    Chat.ChatNotifications chatNotifications,
    Realtime.LiveEvents liveEvents,
    DeviceTokenService devices,
    IOptions<NotificationOptions> options,
    ILogger<OutboxProcessor> logger)
{
    /// <summary>Handles the events that are due now; returns how many were handled (sent or not).</summary>
    public async Task<int> ProcessDueAsync(CancellationToken ct)
    {
        var settings = options.Value;
        var now = clock.UtcNow.UtcDateTime;
        var due = await db.Set<OutboxMessage>().AsNoTracking()
            .Where(m => m.Channel == null
                        && (m.Status == OutboxStatus.Pending || m.Status == OutboxStatus.Failed
                            || m.Status == OutboxStatus.Processing)
                        && m.NextAttemptAt <= now)
            .OrderBy(m => m.Id)
            .Select(m => new { m.Id, m.Status, m.NextAttemptAt })
            .Take(settings.BatchSize)
            .ToListAsync(ct).ConfigureAwait(false);

        var handled = 0;
        foreach (var candidate in due)
        {
            // Claim it: only one worker wins, the others see 0 rows changed and skip it.
            var claimUntil = now.AddSeconds(settings.ClaimSeconds);
            var claimed = await db.Set<OutboxMessage>()
                .Where(m => m.Id == candidate.Id && m.Status == candidate.Status && m.NextAttemptAt == candidate.NextAttemptAt)
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.Status, OutboxStatus.Processing)
                    .SetProperty(m => m.NextAttemptAt, claimUntil), ct)
                .ConfigureAwait(false);
            if (claimed == 1)
            {
                await ProcessOneAsync(candidate.Id, ct).ConfigureAwait(false);
                handled++;
            }
        }

        return handled;
    }

    private async Task ProcessOneAsync(long messageId, CancellationToken ct)
    {
        try
        {
            var message = await db.Set<OutboxMessage>().FirstAsync(m => m.Id == messageId, ct).ConfigureAwait(false);
            var alreadyWritten = await db.Set<Notification>().AnyAsync(n => n.OutboxMessageId == messageId, ct)
                .ConfigureAwait(false);
            if (!alreadyWritten)
            {
                var planned = await planner.PlanAsync(message, ct).ConfigureAwait(false);
                if (message.MessageType == Chat.ChatNotifications.EventType)
                {
                    await chatNotifications.GroupAsync(planned, ct).ConfigureAwait(false);
                }

                db.Set<Notification>().AddRange(planned);
                await db.SaveChangesAsync(ct).ConfigureAwait(false);
            }

            var toDeliver = await db.Set<Notification>()
                .Where(n => n.OutboxMessageId == messageId && n.DeliveredAt == null)
                .ToListAsync(ct).ConfigureAwait(false);
            foreach (var notification in toDeliver)
            {
                await DeliverAsync(notification, ct).ConfigureAwait(false);
                notification.DeliveredAt = clock.UtcNow.UtcDateTime;
                await db.SaveChangesAsync(ct).ConfigureAwait(false);
            }

            // Live updates for open screens (D-097); repeating them after a retry is harmless.
            var all = await db.Set<Notification>().AsNoTracking().Where(n => n.OutboxMessageId == messageId)
                .ToListAsync(ct).ConfigureAwait(false);
            await liveEvents.PublishAsync(message, all, ct).ConfigureAwait(false);

            message.Status = OutboxStatus.Sent;
            message.ProcessedAt = clock.UtcNow.UtcDateTime;
            message.LastError = null;
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            db.ChangeTracker.Clear();
            await RecordFailureAsync(messageId, error, ct).ConfigureAwait(false);
        }
    }

    private async Task DeliverAsync(Notification notification, CancellationToken ct)
    {
        var data = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["notificationId"] = notification.PublicId.ToString(),
            ["type"] = notification.Type,
        };
        if (NotificationLinks.AppUrl(notification.Side, notification.DeepLink) is { } url)
        {
            data["url"] = url;
        }

        var app = notification.Side == NotificationSide.Customer ? ClientApp.CustomerApp : ClientApp.ProviderApp;
        var result = await devices.SendToUserAsync(notification.UserId, notification.Title, notification.Body, data, app,
            ct).ConfigureAwait(false);
        if (result.Errors.Count > 0)
        {
            // Errors for single addresses (a bad address, a message too large) won't get better by retrying.
            LogPushErrors(notification.Id, string.Join(", ", result.Errors));
        }
    }

    private async Task RecordFailureAsync(long messageId, Exception error, CancellationToken ct)
    {
        var message = await db.Set<OutboxMessage>().FirstAsync(m => m.Id == messageId, ct).ConfigureAwait(false);
        var now = clock.UtcNow.UtcDateTime;
        message.Attempts++;
        message.LastError = error.Message.Length > 1000 ? error.Message[..1000] : error.Message;
        if (message.Attempts >= options.Value.MaxAttempts)
        {
            message.Status = OutboxStatus.Dead;
            message.ProcessedAt = now;
            LogDead(error, messageId, message.MessageType, message.Attempts);
        }
        else
        {
            // 30 s, 1 min, 2 min, … up to an hour.
            var wait = TimeSpan.FromSeconds(Math.Min(3600, 30 * Math.Pow(2, message.Attempts - 1)));
            message.Status = OutboxStatus.Failed;
            message.NextAttemptAt = now + wait;
            LogRetry(error, messageId, message.MessageType, message.Attempts, wait.TotalSeconds);
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Event {MessageId} ({Type}) failed on try {Attempt}; trying again in {Seconds} s")]
    private partial void LogRetry(Exception error, long messageId, string type, int attempt, double seconds);

    [LoggerMessage(Level = LogLevel.Error, Message = "Event {MessageId} ({Type}) given up after {Attempts} tries")]
    private partial void LogDead(Exception error, long messageId, string type, int attempts);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Push for notification {NotificationId} had errors: {Errors}")]
    private partial void LogPushErrors(long notificationId, string errors);
}
