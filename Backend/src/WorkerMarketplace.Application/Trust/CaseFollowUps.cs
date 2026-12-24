using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Application.Trust;

/// <summary>
/// Completion follow-ups (UX-31, FR-DSP-011): handed-in work the customer has neither confirmed nor disputed for 48
/// hours gets a system case for the support queue. The agent asks the customer through the case and escalates with
/// "needs manual completion"; an admin then completes the booking by hand with that case. One case per booking. Run
/// by the booking timers in the API (and by hand in tests).
/// </summary>
public sealed class CaseFollowUps(IAppDbContext db, IClock clock, ICaseNumbers caseNumbers, IBookingCalendar calendar,
    Microsoft.Extensions.Options.IOptions<Operations.Settings.RuleOptions> rules)
{
    private const int BatchSize = 50;

    /// <summary>Opens the follow-up cases now due. Returns how many were opened.</summary>
    public async Task<int> OpenDueAsync(CancellationToken ct)
    {
        var cutoff = clock.UtcNow.UtcDateTime.AddHours(-rules.Value.CompletionFollowUpHours);
        var due = await db.Set<Booking>().AsNoTracking()
            .Where(b => b.Status == BookingStatus.WorkSubmitted && !b.HasOpenDispute && b.WorkSubmittedAt <= cutoff
                        && !db.Set<SupportCase>().Any(c => c.BookingId == b.Id && c.Type == CaseType.CompletionFollowUp))
            .OrderBy(b => b.WorkSubmittedAt).Take(BatchSize)
            .Select(b => new { b.Id, b.ProviderId }).ToListAsync(ct).ConfigureAwait(false);

        var opened = 0;
        foreach (var key in due)
        {
            var strategy = db.Database.CreateExecutionStrategy();
            var made = false;
            await strategy.ExecuteAsync(async token =>
            {
                await using var transaction = await db.BeginTransactionIfNoneAsync(token).ConfigureAwait(false);
                await calendar.LockProviderAsync(key.ProviderId, token).ConfigureAwait(false);
                var booking = await db.Set<Booking>().AsNoTracking().FirstAsync(b => b.Id == key.Id, token).ConfigureAwait(false);
                if (booking.Status != BookingStatus.WorkSubmitted || booking.HasOpenDispute
                    || await db.Set<SupportCase>().AnyAsync(c => c.BookingId == key.Id && c.Type == CaseType.CompletionFollowUp, token)
                        .ConfigureAwait(false))
                {
                    return;
                }

                var now = clock.UtcNow.UtcDateTime;
                var (firstResponseDue, resolutionDue) = SupportHours.DisputeDueDates(now);
                var followUp = new SupportCase
                {
                    CaseNumber = await caseNumbers.NextCaseNumberAsync(token).ConfigureAwait(false),
                    Type = CaseType.CompletionFollowUp,
                    BookingId = booking.Id,
                    RaisedByUserId = null,
                    RaisedByRole = ActorRoles.System,
                    AgainstUserId = booking.CustomerUserId,
                    Status = CaseStatus.Open,
                    FirstResponseDueAt = firstResponseDue,
                    ResolutionDueAt = resolutionDue,
                };
                db.Set<SupportCase>().Add(followUp);
                await db.SaveChangesOrFailIfChangedAsync(token).ConfigureAwait(false);
                db.Set<CaseMessage>().Add(new CaseMessage
                {
                    CaseId = followUp.Id,
                    Visibility = CaseMessageVisibility.Internal,
                    Body = $"Work on {booking.BookingNumber} was handed in {rules.Value.CompletionFollowUpHours} hours ago and the "
                           + "customer has not confirmed or reported a problem. Please check with the customer.",
                });
                await db.SaveChangesOrFailIfChangedAsync(token).ConfigureAwait(false);
                await transaction.CommitIfStartedAsync(token).ConfigureAwait(false);
                made = true;
            }, ct).ConfigureAwait(false);
            if (made)
            {
                opened++;
            }
        }

        return opened;
    }
}
