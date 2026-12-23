using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Bookings.Contracts;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Communication;
using WorkerMarketplace.Application.Payments;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Application.Quotes.Contracts;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Quotes;

namespace WorkerMarketplace.Application.Quotes;

/// <summary>
/// The customer decides on a price sent on their booking. Approving the main price lets work start; approving extra
/// work adds it to the total. Turning down the main price ends the job or asks for a new one (the third turned-down
/// price ends it); turning down extra work leaves only the original work.
/// </summary>
public sealed class QuoteDecisionService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    IBookingCalendar calendar,
    BookingQuoteLinks links,
    BookingLookups lookups,
    QuoteVersions versions,
    BookingHistory history,
    OutboxWriter outbox,
    IOptions<QuoteOptions> options,
    BookingCharges charges)
{
    public const string EndJob = "end";
    public const string AskNewPrice = "ask-new-price";
    public const string CustomerEndedPolicy = "customer-ended-after-price";
    public const string ThirdRejectionPolicy = "third-price-rejected";

    /// <summary>POST /quotes/{id}/versions/{n}/approve.</summary>
    public async Task<BookingQuoteAnswer> ApproveAsync(Guid quoteId, int versionNo, CancellationToken ct)
    {
        var (quote, version, booking) = await DecideAsync(quoteId, versionNo, async (quote, version, booking, now) =>
        {
            // The price approved before stays exactly as it was, marked superseded.
            var approvedBefore = await db.Set<QuoteVersion>()
                .Where(v => v.QuoteId == quote.Id && v.Status == QuoteVersionStatus.Approved)
                .ToListAsync(ct).ConfigureAwait(false);
            approvedBefore.ForEach(v => v.Status = QuoteVersionStatus.Superseded);
            version.Status = QuoteVersionStatus.Approved;
            var fromStatus = booking.Status;
            if (BookingQuoteLinks.IsMain(quote))
            {
                booking.Status = BookingStatus.QuotationApproved;
                booking.ApprovedQuoteVersionId = version.Id;
                booking.EstimatedTotal = version.Total;
            }
            else
            {
                // A changed extra-work price replaces the one approved before.
                booking.EstimatedTotal = (booking.EstimatedTotal ?? 0) - approvedBefore.Sum(v => v.Total)
                                         + version.Total;
            }

            history.Record(booking, fromStatus, BookingActions.ApproveQuote, booking.CustomerUserId,
                ActorRoles.Customer, now, repeatKey: $"{quote.PublicId}:{version.VersionNo}");
            outbox.Add("quote.approved", new { quoteId = quote.PublicId, version.VersionNo },
                $"quote.approved:{quote.PublicId}:{version.VersionNo}");
        }, ct).ConfigureAwait(false);

        return new BookingQuoteAnswer(await versions.ViewAsync(quote, version, ct).ConfigureAwait(false),
            SummaryOf(booking));
    }

    /// <summary>POST /quotes/{id}/versions/{n}/reject.</summary>
    public async Task<RejectedQuote> RejectAsync(Guid quoteId, int versionNo, RejectQuoteRequest input,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var reasonId = await RejectReasonAsync(input, ct).ConfigureAwait(false);
        var note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim();
        var outcomeText = "";
        var (quote, version, booking) = await DecideAsync(quoteId, versionNo, async (quote, version, booking, now) =>
        {
            version.Status = QuoteVersionStatus.Rejected;
            var fromStatus = booking.Status;
            if (!BookingQuoteLinks.IsMain(quote))
            {
                outcomeText = "The provider will finish only the original work.";
            }
            else
            {
                if (input.Outcome is null)
                {
                    throw FieldErrors.Invalid("outcome", "REQUIRED",
                        "Please choose whether to end the job or ask for a new price.");
                }

                outcomeText = await TurnDownMainPriceAsync(quote, booking, input.Outcome, now, ct)
                    .ConfigureAwait(false);
            }

            history.Record(booking, fromStatus, BookingActions.RejectQuote, booking.CustomerUserId,
                ActorRoles.Customer, now, reasonId, note, $"{quote.PublicId}:{version.VersionNo}");
            outbox.Add("quote.rejected", new { quoteId = quote.PublicId, version.VersionNo },
                $"quote.rejected:{quote.PublicId}:{version.VersionNo}");
        }, ct).ConfigureAwait(false);

        return new RejectedQuote(await versions.ViewAsync(quote, version, ct).ConfigureAwait(false),
            SummaryOf(booking), outcomeText);
    }

    /// <summary>
    /// The customer's choice after turning down the main price. A third turned-down price always ends the job.
    /// A changed price on an approved job just leaves the approved price in force.
    /// </summary>
    private async Task<string> TurnDownMainPriceAsync(Quote quote, Booking booking, string outcome, DateTime now,
        CancellationToken ct)
    {
        var rejectedBefore = await db.Set<QuoteVersion>()
            .CountAsync(v => v.QuoteId == quote.Id && v.Status == QuoteVersionStatus.Rejected, ct)
            .ConfigureAwait(false);
        var limitReached = rejectedBefore + 1 >= options.Value.MaxRejectedPrices;
        if (outcome == EndJob || limitReached)
        {
            var policy = limitReached && outcome != EndJob ? ThirdRejectionPolicy : CustomerEndedPolicy;
            await CancelAsync(booking, policy, now, ct).ConfigureAwait(false);
            return limitReached && outcome != EndJob
                ? "This was the third price turned down, so the job has ended."
                : "The job has ended.";
        }

        if (booking.ApprovedQuoteVersionId is not null)
        {
            booking.Status = BookingStatus.QuotationApproved;
            return "The price you approved before still stands.";
        }

        booking.Status = quote.Purpose == QuotePurpose.OnSite ? BookingStatus.Arrived : BookingStatus.Inspection;
        booking.NewPriceDueAt = now.AddHours(options.Value.NewPriceHours);
        return $"The provider has {options.Value.NewPriceHours} hours to send a new price.";
    }

    /// <summary>
    /// The job ends as the customer's choice. The inspection fee is due after an inspection visit, the visit fee
    /// after an on-site price; nothing for a job chosen from quotes.
    /// </summary>
    private async Task CancelAsync(Booking booking, string policy, DateTime now, CancellationToken ct)
    {
        booking.Status = BookingStatus.Cancelled;
        booking.CancelledAt = now;
        booking.CancelledByUserId = booking.CustomerUserId;
        booking.CancelledByRole = ActorRoles.Customer;
        booking.CancelReasonCodeId = await db.Set<ReasonCode>()
            .Where(r => r.ListCode == ReasonLists.SystemCancel && r.Code == policy)
            .Select(r => r.Id).FirstAsync(ct).ConfigureAwait(false);
        booking.CancelPolicyCode = policy;
        booking.CancelCustomerCaused = true;
        booking.CancellationFee = FeeAfterTurnedDownPrice(booking);
        booking.NewPriceDueAt = null;
        await lookups.EndAssignmentOnCancelAsync(booking.Id, now, ct).ConfigureAwait(false);
        await charges.OnCancelledAsync(booking, ct).ConfigureAwait(false);
    }

    /// <summary>The fee due when a job ends over its price (amounts are still to be confirmed by the owner).</summary>
    internal static decimal? FeeAfterTurnedDownPrice(Booking booking) => booking.BookingType switch
    {
        BookingType.Inspection => booking.InspectionFee,
        BookingType.FixedPrice => booking.VisitFee,
        _ => null,
    };

    /// <summary>
    /// Shared steps: the customer's own booking, the latest version still waiting, not expired, and the booking at
    /// the point where this price is decided. Everything happens under the provider lock.
    /// </summary>
    private async Task<(Quote Quote, QuoteVersion Version, Booking Booking)> DecideAsync(Guid quoteId,
        int versionNo, Func<Quote, QuoteVersion, Booking, DateTime, Task> decide, CancellationToken ct)
    {
        var customerId = currentUser.RequireUserId();
        var quote = await db.Set<Quote>().AsNoTracking().FirstOrDefaultAsync(q => q.PublicId == quoteId, ct)
                        .ConfigureAwait(false)
                    ?? throw AppException.NotFound();
        var bookingKey = await links.BookingOfAsync(quote, ct).ConfigureAwait(false);
        if (bookingKey is null)
        {
            var ownRequest = await db.Set<JobRequest>()
                .AnyAsync(r => r.Id == quote.JobRequestId && r.CustomerUserId == customerId, ct).ConfigureAwait(false);
            throw ownRequest
                ? new AppException(ErrorKind.Conflict, BookingErrors.InvalidStateTransition,
                    "Choose this price from your request instead.")
                : AppException.NotFound();
        }

        if (bookingKey.CustomerUserId != customerId)
        {
            throw AppException.NotFound();
        }

        QuoteVersion? version = null;
        Booking? booking = null;
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async attemptToken =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(attemptToken).ConfigureAwait(false);
            await calendar.LockProviderAsync(bookingKey.ProviderId, attemptToken).ConfigureAwait(false);
            booking = await db.Set<Booking>().FirstAsync(b => b.Id == bookingKey.Id, attemptToken)
                .ConfigureAwait(false);
            await db.Entry(booking).ReloadAsync(attemptToken).ConfigureAwait(false);
            var latestNo = await db.Set<Quote>().Where(q => q.Id == quote.Id).Select(q => q.CurrentVersionNo)
                .FirstAsync(attemptToken).ConfigureAwait(false);
            version = await db.Set<QuoteVersion>()
                          .FirstOrDefaultAsync(v => v.QuoteId == quote.Id && v.VersionNo == versionNo, attemptToken)
                          .ConfigureAwait(false)
                      ?? throw AppException.NotFound();
            await db.Entry(version).ReloadAsync(attemptToken).ConfigureAwait(false);
            var now = clock.UtcNow.UtcDateTime;
            EnsureDecidable(quote, version, latestNo, booking, now);

            version.DecidedByUserId = customerId;
            version.DecidedAt = now;
            version.DecisionChannel = await ChannelAsync(customerId, attemptToken).ConfigureAwait(false);
            await decide(quote, version, booking, now).ConfigureAwait(false);
            await db.SaveChangesOrFailIfChangedAsync(attemptToken).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(attemptToken).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);

        return (quote, version!, booking!);
    }

    private static void EnsureDecidable(Quote quote, QuoteVersion version, int latestNo, Booking booking,
        DateTime now)
    {
        if (version.VersionNo != latestNo || version.Status == QuoteVersionStatus.Superseded)
        {
            throw QuoteErrors.Superseded(latestNo);
        }

        var expectedStatus = BookingQuoteLinks.IsMain(quote)
            ? BookingStatus.QuotationPending
            : BookingStatus.InProgress;
        if (version.Status != QuoteVersionStatus.Submitted || booking.Status != expectedStatus)
        {
            throw BookingErrors.InvalidState(booking.Status, [], "This price has already been decided.");
        }

        if (version.ValidUntil <= now)
        {
            throw QuoteErrors.Expired();
        }
    }

    /// <summary>A reason from the quote-reject list is optional (the list is still empty); text if it asks.</summary>
    private async Task<int?> RejectReasonAsync(RejectQuoteRequest input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.ReasonCode))
        {
            return null;
        }

        var reason = await db.Set<ReasonCode>().AsNoTracking()
                         .FirstOrDefaultAsync(r => r.ListCode == ReasonLists.QuoteReject
                                                   && r.Code == input.ReasonCode && r.IsActive, ct)
                         .ConfigureAwait(false)
                     ?? throw FieldErrors.Invalid("reasonCode", "INVALID_VALUE",
                         "Please choose a reason from the list.");
        if (reason.RequiresText && string.IsNullOrWhiteSpace(input.Note))
        {
            throw FieldErrors.Invalid("note", "REQUIRED", "Please say a few words about the reason.");
        }

        return reason.Id;
    }

    private async Task<DecisionChannel> ChannelAsync(long customerId, CancellationToken ct)
    {
        var platform = await db.Set<UserSession>().AsNoTracking()
            .Where(s => s.UserId == customerId && s.RevokedAt == null)
            .OrderByDescending(s => s.LastSeenAt)
            .Select(s => s.Platform)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        return platform == "web" ? DecisionChannel.Web : DecisionChannel.App;
    }

    private BookingSummary SummaryOf(Booking booking) =>
        new(booking.PublicId, booking.BookingNumber, booking.BookingType, booking.Status,
            AllowedActions.For(booking, BookingCaller.Customer, clock.UtcNow.UtcDateTime),
            EstimatedTotal: booking.EstimatedTotal);
}
