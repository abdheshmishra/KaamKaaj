using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Bookings.Contracts;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Companies;
using WorkerMarketplace.Application.Discovery;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Application.Quotes;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Quotes;

namespace WorkerMarketplace.Application.Bookings;

/// <summary>
/// The provider's answer to a booking request: accept or decline. An individual worker answers for themself; for a
/// company, any company admin answers. Both run under the provider lock, so two admins pressing "Accept" at the same
/// moment can't both win.
/// </summary>
public sealed class BookingResponseService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    IBookingCalendar calendar,
    CurrentProviderLookup providers,
    CurrentCompanyLookup companies,
    EligibleProviderFinder finder,
    BookingHistory history,
    JobRequestReopener reopener)
{
    public const string ProviderRejectPolicy = "provider-reject";

    /// <summary>
    /// POST /bookings/{id}/accept. A fixed-price job becomes Accepted for an individual, or Assigned for a company
    /// (waiting for the admin to pick a member). A job chosen from quotes becomes QuotationApproved, with the chosen
    /// price approved; an inspection visit becomes Accepted. A company picks the member for those next.
    /// </summary>
    public async Task<BookingSummary> AcceptAsync(Guid bookingId, CancellationToken ct)
    {
        var (provider, caller) = await CallerAsync(ct).ConfigureAwait(false);
        return await AnswerAsync(bookingId, provider, caller, async booking =>
        {
            await EnsureCanTakeAsync(booking, provider, ct).ConfigureAwait(false);
            var now = clock.UtcNow.UtcDateTime;
            var isCompany = provider.Type == ProviderType.Company;
            booking.AcceptedAt = now;
            booking.Status = booking.BookingType switch
            {
                BookingType.Quotation => BookingStatus.QuotationApproved,
                BookingType.Inspection => BookingStatus.Accepted,
                _ => isCompany ? BookingStatus.Assigned : BookingStatus.Accepted,
            };
            if (booking.BookingType == BookingType.Quotation)
            {
                await ApproveChosenQuoteAsync(booking, ct).ConfigureAwait(false);
            }

            // An individual does the job themself, so the time is theirs from now on.
            if (!isCompany)
            {
                db.Set<BookingAssignment>().Add(new BookingAssignment
                {
                    BookingId = booking.Id, ProviderId = provider.Id, ProviderType = ProviderType.Individual,
                    SlotStart = booking.SlotStart, SlotEnd = booking.SlotEnd,
                    AssignedByUserId = currentUser.RequireUserId(), AssignedAt = now,
                });
            }

            return (BookingActions.Accept, null, null);
        }, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// POST /bookings/{id}/reject: the request is cancelled with the provider's reason. No fee. A booking chosen from
    /// quotes gives the customer their request back.
    /// </summary>
    public async Task<BookingSummary> RejectAsync(Guid bookingId, RejectRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var (provider, caller) = await CallerAsync(ct).ConfigureAwait(false);
        var reason = await RejectReasonAsync(input, ct).ConfigureAwait(false);
        var note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim();
        return await AnswerAsync(bookingId, provider, caller, async booking =>
        {
            booking.Status = BookingStatus.Cancelled;
            booking.CancelledAt = clock.UtcNow.UtcDateTime;
            booking.CancelledByUserId = currentUser.RequireUserId();
            booking.CancelledByRole = ActorRoles.Provider;
            booking.CancelReasonCodeId = reason.Id;
            booking.CancelNote = note;
            booking.CancelPolicyCode = ProviderRejectPolicy;
            await reopener.ReopenAsync(booking, ct).ConfigureAwait(false);
            return (BookingActions.Reject, (int?)reason.Id, note);
        }, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// The shared steps of both answers: find the booking, lock the provider, check it is still waiting for an
    /// answer, apply the change, record it and save.
    /// </summary>
    private async Task<BookingSummary> AnswerAsync(Guid bookingId, Provider provider, BookingCaller caller,
        Func<Booking, Task<(string Action, int? ReasonId, string? Note)>> change, CancellationToken ct)
    {
        var exists = await db.Set<Booking>().AnyAsync(b => b.PublicId == bookingId && b.ProviderId == provider.Id, ct)
            .ConfigureAwait(false);
        if (!exists)
        {
            throw caller == BookingCaller.CompanyAdmin
                ? await companies.DenyOtherCompanyAsync("Booking", bookingId, ct).ConfigureAwait(false)
                : AppException.NotFound();
        }

        Booking? booking = null;
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async attemptToken =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(attemptToken).ConfigureAwait(false);
            await calendar.LockProviderAsync(provider.Id, attemptToken).ConfigureAwait(false);

            // Read again under the lock: another admin may have answered a moment ago.
            booking = await db.Set<Booking>().FirstAsync(b => b.PublicId == bookingId, attemptToken)
                .ConfigureAwait(false);
            await db.Entry(booking).ReloadAsync(attemptToken).ConfigureAwait(false);
            var now = clock.UtcNow.UtcDateTime;
            if (booking.Status != BookingStatus.Requested)
            {
                throw BookingErrors.WrongState(booking.Status, AllowedActions.For(booking, caller, now));
            }

            if (booking.ResponseDueAt is { } due && now > due)
            {
                throw BookingErrors.ResponseTooLate();
            }

            var (action, reasonId, note) = await change(booking).ConfigureAwait(false);
            history.Record(booking, BookingStatus.Requested, action, currentUser.RequireUserId(),
                AllowedActions.ActorRoleOf(caller), now, reasonId, note);
            await db.SaveChangesOrFailIfChangedAsync(attemptToken).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(attemptToken).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);

        return new BookingSummary(booking!.PublicId, booking.BookingNumber, booking.BookingType, booking.Status,
            AllowedActions.For(booking, caller, clock.UtcNow.UtcDateTime), AssignDueAtUtc: booking.AssignDueAt);
    }

    /// <summary>
    /// The provider can still do the job: still offers the service in that ward at an accepted rate, and has room —
    /// an individual has no other job at that time; a company has a free member for it.
    /// </summary>
    private async Task EnsureCanTakeAsync(Booking booking, Provider provider, CancellationToken ct)
    {
        var service = await db.Set<Service>().AsNoTracking().FirstAsync(s => s.Id == booking.ServiceId, ct)
            .ConfigureAwait(false);
        var slot = new TimeSlot(booking.SlotStart, booking.SlotEnd);
        var day = SlotGrid.NepalDateOf(slot.StartUtc);
        var found = await finder.FindAsync(service, booking.WardId, day, day, provider.Id, ct,
            forQuotes: booking.BookingType != BookingType.FixedPrice).ConfigureAwait(false);
        var calendarOfProvider = found.FirstOrDefault() ?? throw BookingErrors.Unavailable();
        if (provider.Type == ProviderType.Individual)
        {
            if (calendarOfProvider.IsBookedAt(slot, booking.Id))
            {
                throw BookingErrors.Taken();
            }
        }
        else if (!calendarOfProvider.HasRoomAt(slot, booking.Id))
        {
            throw BookingErrors.NoFreeMember();
        }
    }

    /// <summary>
    /// The price the customer chose becomes the approved price. The decision on it stays the customer's choice.
    /// </summary>
    private async Task ApproveChosenQuoteAsync(Booking booking, CancellationToken ct)
    {
        var chosen = await (from version in db.Set<QuoteVersion>()
                            join quote in db.Set<Quote>() on version.QuoteId equals quote.Id
                            where quote.JobRequestId == booking.JobRequestId && quote.ProviderId == booking.ProviderId
                                  && version.Status == QuoteVersionStatus.Selected
                            select version)
            .FirstAsync(ct).ConfigureAwait(false);
        chosen.Status = QuoteVersionStatus.Approved;
        booking.ApprovedQuoteVersionId = chosen.Id;
    }

    private async Task<(Provider Provider, BookingCaller Caller)> CallerAsync(CancellationToken ct)
    {
        var provider = await providers.FindMyProviderAsync(ct).ConfigureAwait(false);
        if (provider.Status != ProviderStatus.Approved)
        {
            throw BookingErrors.Unavailable();
        }

        var caller = provider.Type == ProviderType.Company
            ? BookingCaller.CompanyAdmin
            : BookingCaller.IndividualWorker;
        return (provider, caller);
    }

    /// <summary>
    /// A reason from the provider-reject list; "other" (and any reason that asks for it) needs a note.
    /// </summary>
    private async Task<ReasonCode> RejectReasonAsync(RejectRequest input, CancellationToken ct)
    {
        var reason = await db.Set<ReasonCode>().AsNoTracking()
                         .FirstOrDefaultAsync(r => r.ListCode == ReasonLists.ProviderReject
                                                   && r.Code == input.ReasonCode && r.IsActive, ct)
                         .ConfigureAwait(false)
                     ?? throw FieldErrors.Invalid("reasonCode", "INVALID_VALUE",
                         "Please choose a reason from the list.");
        if (reason.RequiresText && string.IsNullOrWhiteSpace(input.Note))
        {
            throw FieldErrors.Invalid("note", "REQUIRED", "Please say a few words about the reason.");
        }

        return reason;
    }
}
