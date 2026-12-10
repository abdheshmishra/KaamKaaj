using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Communication;
using WorkerMarketplace.Application.Quotes;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Communication;
using WorkerMarketplace.Core.Operations;

namespace WorkerMarketplace.Application.Bookings;

/// <summary>
/// Booking changes nobody asks for: they happen because time ran out. Run every minute by a background job in the
/// API (and by hand in tests).
/// </summary>
public sealed class BookingTimers(
    IAppDbContext db,
    IClock clock,
    IBookingCalendar calendar,
    BookingHistory history,
    OutboxWriter outbox,
    BookingLookups lookups,
    JobRequestReopener reopener)
{
    public const string NoResponsePolicy = "provider-no-response";
    public const string UnassignedPolicy = "company-unassigned-at-slot-start";
    public const string NoNewPricePolicy = "no-new-price";
    public const string AssignmentOverdueMessage = "booking.assignment-overdue";
    private const int BatchSize = 100;

    /// <summary>Where a booking waits for a new price: back at the inspection, or on site.</summary>
    private static readonly BookingStatus[] WaitingForPrice = [BookingStatus.Inspection, BookingStatus.Arrived];

    /// <summary>
    /// Requests the provider did not answer in time are cancelled, so the customer can choose someone else (a booking
    /// chosen from quotes gives the customer their request back). Returns how many were cancelled.
    /// </summary>
    public async Task<int> CancelUnansweredRequestsAsync(CancellationToken ct)
    {
        var now = clock.UtcNow.UtcDateTime;
        var overdue = await db.Set<Booking>().AsNoTracking()
            .Where(b => b.Status == BookingStatus.Requested && b.ResponseDueAt < now)
            .OrderBy(b => b.ResponseDueAt)
            .Select(b => new BookingKey(b.Id, b.ProviderId))
            .Take(BatchSize)
            .ToListAsync(ct).ConfigureAwait(false);

        return await CancelEachAsync(overdue, NoResponsePolicy,
            booking => Task.FromResult(booking.Status == BookingStatus.Requested
                                       && booking.ResponseDueAt < clock.UtcNow.UtcDateTime),
            BookingActions.Expire, ActorRoles.System, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Company jobs that still have no member when the start time comes are cancelled. The company is counted as the
    /// side that cancelled (no fee for the customer). Returns how many were cancelled.
    /// </summary>
    public async Task<int> CancelUnassignedJobsAsync(CancellationToken ct)
    {
        var now = clock.UtcNow.UtcDateTime;
        var unassigned = await lookups.WaitingForMember(db.Set<Booking>().AsNoTracking())
            .Where(b => b.SlotStart <= now)
            .OrderBy(b => b.SlotStart)
            .Select(b => new BookingKey(b.Id, b.ProviderId))
            .Take(BatchSize)
            .ToListAsync(ct).ConfigureAwait(false);

        return await CancelEachAsync(unassigned, UnassignedPolicy,
            booking => lookups.WaitingForMember(db.Set<Booking>().Where(b => b.Id == booking.Id))
                .AnyAsync(b => b.SlotStart <= now, ct),
            BookingActions.CancelUnassigned, ActorRoles.Provider, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// The customer turned down a price and asked for a new one, but none came in time: the job is cancelled on the
    /// provider's side (no fee for the customer). Returns how many were cancelled.
    /// </summary>
    public async Task<int> CancelWithoutNewPriceAsync(CancellationToken ct)
    {
        var now = clock.UtcNow.UtcDateTime;
        var overdue = await db.Set<Booking>().AsNoTracking()
            .Where(b => WaitingForPrice.Contains(b.Status) && b.NewPriceDueAt < now)
            .OrderBy(b => b.NewPriceDueAt)
            .Select(b => new BookingKey(b.Id, b.ProviderId))
            .Take(BatchSize)
            .ToListAsync(ct).ConfigureAwait(false);

        return await CancelEachAsync(overdue, NoNewPricePolicy,
            booking => Task.FromResult(WaitingForPrice.Contains(booking.Status)
                                       && booking.NewPriceDueAt < clock.UtcNow.UtcDateTime),
            BookingActions.NoNewPrice, ActorRoles.Provider, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Once the "assign by" time has passed, the company admin is reminded (once per job) to pick a member.
    /// Returns how many reminders were queued.
    /// </summary>
    public async Task<int> RemindOverdueAssignmentsAsync(CancellationToken ct)
    {
        var now = clock.UtcNow.UtcDateTime;
        var overdue = await lookups.WaitingForMember(db.Set<Booking>().AsNoTracking())
            .Where(b => b.AssignDueAt < now && b.SlotStart > now)
            .Where(b => !db.Set<OutboxMessage>()
                .Any(m => m.IdempotencyKey == AssignmentOverdueMessage + ":" + b.PublicId.ToString()))
            .OrderBy(b => b.AssignDueAt)
            .Select(b => new { b.PublicId, b.ProviderId, b.SlotStart })
            .Take(BatchSize)
            .ToListAsync(ct).ConfigureAwait(false);

        foreach (var booking in overdue)
        {
            outbox.Add(AssignmentOverdueMessage,
                new { bookingId = booking.PublicId, booking.ProviderId, slotStartUtc = booking.SlotStart },
                $"{AssignmentOverdueMessage}:{booking.PublicId}");
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return overdue.Count;
    }

    private async Task<int> CancelEachAsync(List<BookingKey> bookings, string policy,
        Func<Booking, Task<bool>> stillDue, string action, string cancelledByRole, CancellationToken ct)
    {
        if (bookings.Count == 0)
        {
            return 0;
        }

        var reasonId = await db.Set<ReasonCode>()
            .Where(r => r.ListCode == ReasonLists.SystemCancel && r.Code == policy)
            .Select(r => r.Id)
            .FirstAsync(ct).ConfigureAwait(false);

        var cancelled = 0;
        foreach (var key in bookings)
        {
            var change = new Cancellation(policy, reasonId, stillDue, action, cancelledByRole);
            if (await CancelOneAsync(key, change, ct).ConfigureAwait(false))
            {
                cancelled++;
            }
        }

        return cancelled;
    }

    /// <summary>One booking in its own transaction, so one failure never holds up the rest.</summary>
    private async Task<bool> CancelOneAsync(BookingKey key, Cancellation change, CancellationToken ct)
    {
        var done = false;
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async attemptToken =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(attemptToken).ConfigureAwait(false);
            await calendar.LockProviderAsync(key.ProviderId, attemptToken).ConfigureAwait(false);
            var booking = await db.Set<Booking>().FirstAsync(b => b.Id == key.BookingId, attemptToken)
                .ConfigureAwait(false);
            await db.Entry(booking).ReloadAsync(attemptToken).ConfigureAwait(false);

            // Someone may have acted just before the lock (answered, or picked a member).
            if (!await change.StillDue(booking).ConfigureAwait(false))
            {
                return;
            }

            var now = clock.UtcNow.UtcDateTime;
            var fromStatus = booking.Status;
            booking.Status = BookingStatus.Cancelled;
            booking.CancelledAt = now;
            booking.CancelledByRole = change.CancelledByRole;
            booking.CancelReasonCodeId = change.ReasonId;
            booking.CancelPolicyCode = change.Policy;
            booking.NewPriceDueAt = null;
            await lookups.EndAssignmentOnCancelAsync(booking.Id, now, attemptToken).ConfigureAwait(false);
            if (fromStatus == BookingStatus.Requested)
            {
                await reopener.ReopenAsync(booking, attemptToken).ConfigureAwait(false);
            }

            history.Record(booking, fromStatus, change.Action, null, ActorRoles.System, now, change.ReasonId);
            await db.SaveChangesOrFailIfChangedAsync(attemptToken).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(attemptToken).ConfigureAwait(false);
            done = true;
        }, ct).ConfigureAwait(false);
        return done;
    }

    private sealed record BookingKey(long BookingId, long ProviderId);

    private sealed record Cancellation(
        string Policy,
        int ReasonId,
        Func<Booking, Task<bool>> StillDue,
        string Action,
        string CancelledByRole);
}
