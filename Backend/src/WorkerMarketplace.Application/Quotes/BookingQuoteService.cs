using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Bookings.Contracts;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Communication;
using WorkerMarketplace.Application.Companies;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Application.Quotes.Contracts;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Quotes;

namespace WorkerMarketplace.Application.Quotes;

/// <summary>
/// The provider's prices on a booking: the price after an inspection visit, the on-site price for a "starting from"
/// service, and extra work found while working. A main price waits for the customer in QuotationPending; extra work
/// leaves the job InProgress but holds back handing in the work until the customer decides. Individual workers send
/// prices themselves; for a company, the company admin does.
/// </summary>
public sealed class BookingQuoteService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    IBookingCalendar calendar,
    CurrentProviderLookup providers,
    CurrentCompanyLookup companies,
    QuoteVersions versions,
    BookingQuoteLinks links,
    BookingLookups lookups,
    BookingHistory history,
    OutboxWriter outbox,
    IOptions<QuoteOptions> options)
{
    /// <summary>POST /bookings/{id}/quotes.</summary>
    public async Task<BookingQuoteAnswer> SubmitAsync(Guid bookingId, BookingQuoteInput input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var provider = await ApprovedProviderAsync(ct).ConfigureAwait(false);
        var purpose = input.StoredPurpose();
        var quoteInput = input.AsQuote();
        var total = versions.Check(quoteInput);

        Quote? quote = null;
        QuoteVersion? version = null;
        var booking = await InTransactionAsync(bookingId, provider, async (booking, now) =>
        {
            await EnsureCanStartAsync(booking, purpose, ct).ConfigureAwait(false);
            EnsureNotBelowStartingPrice(booking, purpose, total);
            var flag = await FlagToResolveAsync(booking, input.ExtraWorkFlagId, ct).ConfigureAwait(false);
            quote = new Quote { BookingId = booking.Id, ProviderId = provider.Id, Purpose = purpose };
            db.Set<Quote>().Add(quote);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            version = await versions.AddAsync(quote, quoteInput, currentUser.RequireUserId(), ct)
                .ConfigureAwait(false);
            if (flag is not null)
            {
                flag.ResolvedQuoteVersionId = version.Id;
                flag.ResolvedAt = now;
            }

            WaitForCustomer(booking, quote, provider, now, BookingActions.SubmitQuote);
        }, ct).ConfigureAwait(false);

        return new BookingQuoteAnswer(await versions.ViewAsync(quote!, version!, ct).ConfigureAwait(false),
            SummaryOf(booking, provider));
    }

    /// <summary>
    /// A new version of a price on a booking (POST /quotes/{id}/versions). A main price can change while the
    /// customer is deciding, after they asked for a new price, or after approval until work starts; extra work while
    /// the job is in progress.
    /// </summary>
    internal async Task<RevisedQuote> ReviseAsync(Quote quoteKey, Guid bookingId, QuoteInput input,
        CancellationToken ct)
    {
        var provider = await ApprovedProviderAsync(ct).ConfigureAwait(false);
        var total = versions.Check(input);
        if (input.ProposedSlotStartUtc is not null || input.ProposedSlotEndUtc is not null)
        {
            throw FieldErrors.Invalid("proposedSlotStartUtc", "NOT_ALLOWED", "The booking already has its time.");
        }

        QuoteVersion? version = null;
        Quote? quote = null;
        var booking = await InTransactionAsync(bookingId, provider, async (booking, now) =>
        {
            quote = await db.Set<Quote>().FirstAsync(q => q.Id == quoteKey.Id, ct).ConfigureAwait(false);
            await db.Entry(quote).ReloadAsync(ct).ConfigureAwait(false);
            if (!CanRevise(booking, quote))
            {
                throw BookingErrors.InvalidState(booking.Status, [], "This price can't be changed now.");
            }

            EnsureNotBelowStartingPrice(booking, quote.Purpose, total);
            version = await versions.AddAsync(quote, input, currentUser.RequireUserId(), ct).ConfigureAwait(false);
            WaitForCustomer(booking, quote, provider, now, BookingActions.ReviseQuote);
        }, ct).ConfigureAwait(false);

        return new RevisedQuote(await versions.ViewAsync(quote!, version!, ct).ConfigureAwait(false),
            SummaryOf(booking, provider));
    }

    /// <summary>
    /// POST /quotes/{id}/versions/{n}/withdraw: the provider takes back a price the customer hasn't decided on.
    /// <list type="bullet">
    /// <item>an answer to an open request, or extra work: just withdrawn;</item>
    /// <item>the price after an inspection: back to Inspection, a new price is due within the set hours;</item>
    /// <item>any other main price (a changed quoted price, an on-site price): the booking is cancelled by the
    /// provider, with no fee for the customer.</item>
    /// </list>
    /// </summary>
    public async Task<WithdrawnQuote> WithdrawAsync(Guid quoteId, int versionNo, WithdrawQuoteRequest input,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var provider = await providers.FindMyProviderAsync(ct).ConfigureAwait(false);
        var quote = await OwnQuoteAsync(quoteId, provider, ct).ConfigureAwait(false);
        var bookingKey = await links.BookingOfAsync(quote, ct).ConfigureAwait(false);
        var version = await db.Set<QuoteVersion>()
                          .FirstOrDefaultAsync(v => v.QuoteId == quote.Id && v.VersionNo == versionNo, ct)
                          .ConfigureAwait(false)
                      ?? throw AppException.NotFound();
        if (bookingKey is null)
        {
            EnsureWaiting(version);
            version.Status = QuoteVersionStatus.Withdrawn;
            outbox.Add("quote.withdrawn", new { quoteId = quote.PublicId, versionNo },
                $"quote.withdrawn:{quote.PublicId}:{versionNo}");
            await db.SaveChangesOrFailIfChangedAsync(ct).ConfigureAwait(false);
            return new WithdrawnQuote(await versions.ViewAsync(quote, version, ct).ConfigureAwait(false), null);
        }

        var cancelReason = await CancelReasonAsync(quote, bookingKey, input, ct).ConfigureAwait(false);
        var booking = await InTransactionAsync(bookingKey.PublicId, provider, async (booking, now) =>
        {
            await db.Entry(version).ReloadAsync(ct).ConfigureAwait(false);
            EnsureWaiting(version);
            version.Status = QuoteVersionStatus.Withdrawn;
            outbox.Add("quote.withdrawn", new { quoteId = quote.PublicId, versionNo, bookingId = booking.PublicId },
                $"quote.withdrawn:{quote.PublicId}:{versionNo}");
            if (!BookingQuoteLinks.IsMain(quote))
            {
                return;
            }

            var fromStatus = booking.Status;
            if (quote.Purpose == QuotePurpose.AfterInspection)
            {
                booking.Status = BookingStatus.Inspection;
                booking.NewPriceDueAt = now.AddHours(options.Value.NewPriceHours);
            }
            else
            {
                booking.Status = BookingStatus.Cancelled;
                booking.CancelledAt = now;
                booking.CancelledByUserId = currentUser.RequireUserId();
                booking.CancelledByRole = ActorRoles.Provider;
                booking.CancelReasonCodeId = cancelReason!.Id;
                booking.CancelNote = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim();
                booking.CancelPolicyCode = "provider-withdrew-price";
                booking.CancelCustomerCaused = false;
                booking.CancellationFee = 0;
                await lookups.EndAssignmentOnCancelAsync(booking.Id, now, ct).ConfigureAwait(false);
            }

            history.Record(booking, fromStatus, BookingActions.WithdrawQuote, currentUser.RequireUserId(),
                RoleOf(provider), now, cancelReason?.Id, booking.CancelNote, $"{quote.PublicId}:{versionNo}");
        }, ct).ConfigureAwait(false);

        return new WithdrawnQuote(await versions.ViewAsync(quote, version, ct).ConfigureAwait(false),
            SummaryOf(booking, provider));
    }

    // ---------- rules ----------

    /// <summary>Which price can be sent at which point of the job; one main price thread per booking.</summary>
    private async Task EnsureCanStartAsync(Booking booking, QuotePurpose purpose, CancellationToken ct)
    {
        if (purpose != QuotePurpose.ExtraWork
            && await links.MainQuoteAsync(booking, ct).ConfigureAwait(false) is not null)
        {
            throw QuoteErrors.ThreadExists();
        }

        var allowed = purpose switch
        {
            QuotePurpose.AfterInspection => booking.BookingType == BookingType.Inspection
                                            && booking.Status == BookingStatus.Inspection,
            QuotePurpose.OnSite => booking.BookingType == BookingType.FixedPrice
                                   && booking.Status == BookingStatus.Arrived
                                   && await IsStartingFromAsync(booking, ct).ConfigureAwait(false),
            _ => booking.Status == BookingStatus.InProgress,
        };
        if (!allowed)
        {
            throw BookingErrors.InvalidState(booking.Status, [], "This price can't be sent at this point of the job.");
        }
    }

    private static bool CanRevise(Booking booking, Quote quote) => quote.Purpose switch
    {
        QuotePurpose.ExtraWork => booking.Status == BookingStatus.InProgress,
        QuotePurpose.AfterInspection => booking.Status is BookingStatus.Inspection
            or BookingStatus.QuotationPending or BookingStatus.QuotationApproved,
        QuotePurpose.OnSite => booking.Status is BookingStatus.Arrived
            or BookingStatus.QuotationPending or BookingStatus.QuotationApproved,
        _ => booking.Status is BookingStatus.QuotationPending or BookingStatus.QuotationApproved,
    };

    /// <summary>
    /// A main price puts the booking in QuotationPending until the customer decides; any wait for a new price ends.
    /// Extra work leaves the status as it is.
    /// </summary>
    private void WaitForCustomer(Booking booking, Quote quote, Provider provider, DateTime now, string action)
    {
        if (!BookingQuoteLinks.IsMain(quote))
        {
            outbox.Add("quote.extra-work", new { bookingId = booking.PublicId, quoteId = quote.PublicId },
                $"quote.extra-work:{quote.PublicId}:{quote.CurrentVersionNo}");
            return;
        }

        var fromStatus = booking.Status;
        booking.Status = BookingStatus.QuotationPending;
        booking.NewPriceDueAt = null;
        history.Record(booking, fromStatus, action, currentUser.RequireUserId(), RoleOf(provider), now,
            repeatKey: $"{quote.PublicId}:{quote.CurrentVersionNo}");
    }

    /// <summary>An on-site price can't be lower than the starting price the customer was shown.</summary>
    private static void EnsureNotBelowStartingPrice(Booking booking, QuotePurpose purpose, decimal total)
    {
        if (purpose == QuotePurpose.OnSite && booking.EstimatedTotal is { } startingPrice && total < startingPrice)
        {
            throw QuoteErrors.BelowStartingPrice(startingPrice);
        }
    }

    private Task<bool> IsStartingFromAsync(Booking booking, CancellationToken ct) =>
        db.Set<Service>().AnyAsync(s => s.Id == booking.ServiceId && s.PriceBasis == PriceBasis.StartingFrom, ct);

    /// <summary>An open extra-work flag on this booking that the price answers; 404 for anything else.</summary>
    private async Task<ExtraWorkFlag?> FlagToResolveAsync(Booking booking, Guid? flagId, CancellationToken ct)
    {
        if (flagId is null)
        {
            return null;
        }

        return await db.Set<ExtraWorkFlag>()
                   .FirstOrDefaultAsync(f => f.PublicId == flagId && f.BookingId == booking.Id
                                                                   && f.ResolvedAt == null, ct)
                   .ConfigureAwait(false)
               ?? throw AppException.NotFound();
    }

    /// <summary>
    /// Taking back an on-site price cancels the booking, so the provider gives a reason from the provider-cancel
    /// list. Null when no reason is needed.
    /// </summary>
    private async Task<ReasonCode?> CancelReasonAsync(Quote quote, Booking booking, WithdrawQuoteRequest input,
        CancellationToken ct)
    {
        var cancels = BookingQuoteLinks.IsMain(quote) && quote.Purpose != QuotePurpose.AfterInspection;
        if (!cancels)
        {
            return null;
        }

        var reason = await db.Set<ReasonCode>().AsNoTracking()
                         .FirstOrDefaultAsync(r => r.ListCode == ReasonLists.ProviderCancel
                                                   && r.Code == input.ReasonCode && r.IsActive, ct)
                         .ConfigureAwait(false)
                     ?? throw FieldErrors.Invalid("reasonCode", "REQUIRED",
                         "Taking back this price cancels the booking. Please choose a reason.");
        if (reason.RequiresText && string.IsNullOrWhiteSpace(input.Note))
        {
            throw FieldErrors.Invalid("note", "REQUIRED", "Please say a few words about the reason.");
        }

        return reason;
    }

    private static void EnsureWaiting(QuoteVersion version)
    {
        if (version.Status != QuoteVersionStatus.Submitted)
        {
            throw new AppException(ErrorKind.Conflict, BookingErrors.InvalidStateTransition,
                    "Only a price still waiting for the customer can be taken back.")
                .WithDetail("currentStatus", version.Status.ToString());
        }
    }

    // ---------- shared steps ----------

    /// <summary>
    /// Finds the provider's booking, locks the provider, reads the booking again, applies the change and saves it
    /// all in one transaction.
    /// </summary>
    private async Task<Booking> InTransactionAsync(Guid bookingId, Provider provider,
        Func<Booking, DateTime, Task> change, CancellationToken ct)
    {
        var exists = await db.Set<Booking>().AnyAsync(b => b.PublicId == bookingId && b.ProviderId == provider.Id, ct)
            .ConfigureAwait(false);
        if (!exists)
        {
            throw provider.Type == ProviderType.Company
                ? await companies.DenyOtherCompanyAsync("Booking", bookingId, ct).ConfigureAwait(false)
                : AppException.NotFound();
        }

        Booking? booking = null;
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async attemptToken =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(attemptToken).ConfigureAwait(false);
            await calendar.LockProviderAsync(provider.Id, attemptToken).ConfigureAwait(false);
            booking = await db.Set<Booking>().FirstAsync(b => b.PublicId == bookingId, attemptToken)
                .ConfigureAwait(false);
            await db.Entry(booking).ReloadAsync(attemptToken).ConfigureAwait(false);
            await change(booking, clock.UtcNow.UtcDateTime).ConfigureAwait(false);
            await db.SaveChangesOrFailIfChangedAsync(attemptToken).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(attemptToken).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
        return booking!;
    }

    private async Task<Quote> OwnQuoteAsync(Guid quoteId, Provider provider, CancellationToken ct)
    {
        var quote = await db.Set<Quote>().FirstOrDefaultAsync(q => q.PublicId == quoteId, ct).ConfigureAwait(false);
        if (quote is null || quote.ProviderId != provider.Id)
        {
            throw quote is not null && provider.Type == ProviderType.Company
                ? await companies.DenyOtherCompanyAsync("Quote", quoteId, ct).ConfigureAwait(false)
                : AppException.NotFound();
        }

        return quote;
    }

    /// <summary>Suspended or not-yet-approved providers can't send prices.</summary>
    private async Task<Provider> ApprovedProviderAsync(CancellationToken ct)
    {
        var provider = await providers.FindMyProviderAsync(ct).ConfigureAwait(false);
        if (provider.Status != ProviderStatus.Approved)
        {
            throw new AppException(ErrorKind.Forbidden, ErrorCodes.ProviderNotApproved,
                "Your provider account can't send prices right now.");
        }

        return provider;
    }

    private BookingSummary SummaryOf(Booking booking, Provider provider) =>
        new(booking.PublicId, booking.BookingNumber, booking.BookingType, booking.Status,
            AllowedActions.For(booking, CallerOf(provider), clock.UtcNow.UtcDateTime),
            EstimatedTotal: booking.EstimatedTotal);

    private static BookingCaller CallerOf(Provider provider) =>
        provider.Type == ProviderType.Company ? BookingCaller.CompanyAdmin : BookingCaller.IndividualWorker;

    private static string RoleOf(Provider provider) => AllowedActions.ActorRoleOf(CallerOf(provider));
}
