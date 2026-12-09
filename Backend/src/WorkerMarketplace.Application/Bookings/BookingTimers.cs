using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Operations;

namespace WorkerMarketplace.Application.Bookings;

/// <summary>
/// Booking changes nobody asks for: they happen because time ran out. Run every minute by a background job in the
/// API (and by hand in tests).
/// </summary>
public sealed class BookingTimers(IAppDbContext db, IClock clock, IBookingCalendar calendar, BookingHistory history)
{
    public const string NoResponsePolicy = "provider-no-response";
    private const int BatchSize = 100;

    /// <summary>
    /// Requests the provider did not answer in time are cancelled, so the customer can choose someone else.
    /// Returns how many were cancelled.
    /// </summary>
    public async Task<int> CancelUnansweredRequestsAsync(CancellationToken ct)
    {
        var now = clock.UtcNow.UtcDateTime;
        var overdue = await db.Set<Booking>().AsNoTracking()
            .Where(b => b.Status == BookingStatus.Requested && b.ResponseDueAt < now)
            .OrderBy(b => b.ResponseDueAt)
            .Select(b => new { b.Id, b.ProviderId })
            .Take(BatchSize)
            .ToListAsync(ct).ConfigureAwait(false);
        if (overdue.Count == 0)
        {
            return 0;
        }

        var reasonId = await db.Set<ReasonCode>()
            .Where(r => r.ListCode == ReasonLists.SystemCancel && r.Code == NoResponsePolicy)
            .Select(r => r.Id)
            .FirstAsync(ct).ConfigureAwait(false);

        var cancelled = 0;
        foreach (var item in overdue)
        {
            if (await CancelOneAsync(item.Id, item.ProviderId, reasonId, ct).ConfigureAwait(false))
            {
                cancelled++;
            }
        }

        return cancelled;
    }

    /// <summary>One booking in its own transaction, so one failure never holds up the rest.</summary>
    private async Task<bool> CancelOneAsync(long bookingId, long providerId, int reasonId, CancellationToken ct)
    {
        var done = false;
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async attemptToken =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(attemptToken).ConfigureAwait(false);
            await calendar.LockProviderAsync(providerId, attemptToken).ConfigureAwait(false);
            var booking = await db.Set<Booking>().FirstAsync(b => b.Id == bookingId, attemptToken)
                .ConfigureAwait(false);
            await db.Entry(booking).ReloadAsync(attemptToken).ConfigureAwait(false);
            var now = clock.UtcNow.UtcDateTime;

            // The provider may have answered just before the lock.
            if (booking.Status != BookingStatus.Requested || booking.ResponseDueAt >= now)
            {
                return;
            }

            booking.Status = BookingStatus.Cancelled;
            booking.CancelledAt = now;
            booking.CancelledByRole = ActorRoles.System;
            booking.CancelReasonCodeId = reasonId;
            booking.CancelPolicyCode = NoResponsePolicy;
            history.Record(booking, BookingStatus.Requested, BookingActions.Expire, null, ActorRoles.System, now,
                reasonId);
            await db.SaveChangesOrFailIfChangedAsync(attemptToken).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(attemptToken).ConfigureAwait(false);
            done = true;
        }, ct).ConfigureAwait(false);
        return done;
    }
}
