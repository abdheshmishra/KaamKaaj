using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Bookings.Contracts;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Companies;
using WorkerMarketplace.Application.Payments;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Application.Quotes;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Quotes;

namespace WorkerMarketplace.Application.Bookings;

/// <summary>
/// Cancelling a booking before the work starts. The customer cancels free until the worker sets off; after that the
/// visit fee is due (the inspection fee for an inspection visit). A provider cancels without a fee for the customer;
/// the cancellation is recorded for review. Once work has started there is no cancelling — the customer reports a
/// problem instead.
/// </summary>
public sealed class BookingCancellationService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    IBookingCalendar calendar,
    CurrentProviderLookup providers,
    CurrentCompanyLookup companies,
    BookingCodes codes,
    BookingHistory history,
    BookingLookups lookups,
    JobRequestReopener reopener,
    BookingCharges charges)
{
    public const string CustomerFreePolicy = "customer-before-travel-free";
    public const string CustomerVisitFeePolicy = "customer-after-travel-visit-fee";
    public const string CustomerInspectionFeePolicy = "customer-after-travel-inspection-fee";
    public const string ProviderPolicy = "provider-cancel";
    public const string MemberUnavailablePolicy = "company-member-unavailable";
    public const string FeeChanged = "CANCELLATION_FEE_CHANGED";
    public const string StaffNoFeePolicy = "admin-cancel-no-fee";

    /// <summary>GET /bookings/{id}/cancel-preview.</summary>
    public async Task<CancelPreview> PreviewAsync(Guid bookingId, string language, CancellationToken ct)
    {
        var side = await SideAsync(ct).ConfigureAwait(false);
        var booking = await FindAsync(bookingId, side, ct).ConfigureAwait(false);
        return await PreviewOfAsync(booking, side, language, ct).ConfigureAwait(false);
    }

    /// <summary>POST /bookings/{id}/cancel.</summary>
    public async Task<CancelledBooking> CancelAsync(Guid bookingId, CancelBookingRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var side = await SideAsync(ct).ConfigureAwait(false);
        CheckFeeField(input, side);
        var reason = await ReasonAsync(input, side, ct).ConfigureAwait(false);
        var note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim();
        var key = await FindAsync(bookingId, side, ct).ConfigureAwait(false);

        Booking? booking = null;
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async attemptToken =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(attemptToken).ConfigureAwait(false);
            await calendar.LockProviderAsync(key.ProviderId, attemptToken).ConfigureAwait(false);
            booking = await db.Set<Booking>().FirstAsync(b => b.Id == key.Id, attemptToken).ConfigureAwait(false);
            await db.Entry(booking).ReloadAsync(attemptToken).ConfigureAwait(false);
            var now = clock.UtcNow.UtcDateTime;
            if (!BookingStatuses.Cancellable.Contains(booking.Status))
            {
                throw BookingErrors.InvalidState(booking.Status, AllowedActions.For(booking, side.Caller, now),
                    "This booking can't be cancelled now. Report a problem instead.");
            }

            // The worker may have set off since the customer looked at the fee.
            var providerPolicy = reason.ListCode == ReasonLists.CompanyMemberUnavailable
                ? MemberUnavailablePolicy
                : ProviderPolicy;
            var (fee, policy) = side.Caller == BookingCaller.Customer ? CustomerFee(booking) : (0m, providerPolicy);
            if (side.Caller == BookingCaller.Customer && input.ExpectedFee != fee)
            {
                var preview = await PreviewOfAsync(booking, side, "en", attemptToken).ConfigureAwait(false);
                throw new AppException(ErrorKind.Conflict, FeeChanged,
                        "The cancellation fee has changed. Please check it again before cancelling.")
                    .WithDetail("preview", preview);
            }

            var fromStatus = booking.Status;
            Cancel(booking, side, reason.Id, note, policy, fee, now);
            await lookups.EndAssignmentOnCancelAsync(booking.Id, now, attemptToken).ConfigureAwait(false);
            await codes.InvalidateAsync(booking.Id, BookingCodePurpose.Arrival, now, attemptToken)
                .ConfigureAwait(false);
            await codes.InvalidateAsync(booking.Id, BookingCodePurpose.Completion, now, attemptToken)
                .ConfigureAwait(false);
            await WithdrawWaitingPricesAsync(booking, attemptToken).ConfigureAwait(false);
            if (fromStatus == BookingStatus.Requested)
            {
                await reopener.ReopenAsync(booking, attemptToken).ConfigureAwait(false);
            }

            history.Record(booking, fromStatus, BookingActions.Cancel, side.UserId,
                AllowedActions.ActorRoleOf(side.Caller), now, reason.Id, note);
            await charges.OnCancelledAsync(booking, attemptToken).ConfigureAwait(false);
            await db.SaveChangesOrFailIfChangedAsync(attemptToken).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(attemptToken).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);

        var cancelled = booking!;
        var cancellationFee = cancelled.CancellationFee ?? 0;
        return new CancelledBooking(cancelled.PublicId, cancelled.BookingNumber, cancelled.BookingType,
            cancelled.Status, cancellationFee, cancellationFee > 0 ? "Unpaid" : null, []);
    }

    /// <summary>
    /// Staff cancel a booking: an admin from the booking page, or a safety suspension (§7, §8). The caller holds the
    /// transaction and the provider lock and has checked the status. A fee is due only when the customer caused it
    /// after the worker set off (the visit fee, or the inspection fee for an inspection visit; FR-CAN-010).
    /// </summary>
    internal async Task CancelByStaffAsync(Booking booking, int reasonId, string note, bool customerCaused,
        long staffUserId, string actorRole, DateTime now, CancellationToken ct)
    {
        var fromStatus = booking.Status;
        var (fee, feePolicy) = customerCaused ? CustomerFee(booking) : (0m, StaffNoFeePolicy);
        booking.Status = BookingStatus.Cancelled;
        booking.CancelledAt = now;
        booking.CancelledByUserId = staffUserId;
        booking.CancelledByRole = actorRole;
        booking.CancelReasonCodeId = reasonId;
        booking.CancelNote = note.Length > 500 ? note[..500] : note;
        booking.CancelPolicyCode = fee > 0 ? feePolicy : StaffNoFeePolicy;
        booking.CancelCustomerCaused = customerCaused;
        booking.CancellationFee = fee > 0 ? fee : null;
        booking.NewPriceDueAt = null;
        await lookups.EndAssignmentOnCancelAsync(booking.Id, now, ct).ConfigureAwait(false);
        await codes.InvalidateAsync(booking.Id, BookingCodePurpose.Arrival, now, ct).ConfigureAwait(false);
        await codes.InvalidateAsync(booking.Id, BookingCodePurpose.Completion, now, ct).ConfigureAwait(false);
        await WithdrawWaitingPricesAsync(booking, ct).ConfigureAwait(false);
        if (fromStatus == BookingStatus.Requested)
        {
            await reopener.ReopenAsync(booking, ct).ConfigureAwait(false);
        }

        history.Record(booking, fromStatus, BookingActions.Cancel, staffUserId, actorRole, now, reasonId, booking.CancelNote);
        await charges.OnCancelledAsync(booking, ct).ConfigureAwait(false);
    }

    // ---------- rules ----------

    /// <summary>
    /// Free until the worker sets off; then the visit fee, or the inspection fee for an inspection visit.
    /// </summary>
    internal static (decimal Fee, string Policy) CustomerFee(Booking booking)
    {
        if (booking.EnRouteAt is null)
        {
            return (0m, CustomerFreePolicy);
        }

        return booking.BookingType == BookingType.Inspection
            ? (booking.InspectionFee ?? 0m, CustomerInspectionFeePolicy)
            : (booking.VisitFee ?? 0m, CustomerVisitFeePolicy);
    }

    private static void Cancel(Booking booking, CallerSide side, int reasonId, string? note, string policy, decimal fee,
        DateTime now)
    {
        var byCustomer = side.Caller == BookingCaller.Customer;
        booking.Status = BookingStatus.Cancelled;
        booking.CancelledAt = now;
        booking.CancelledByUserId = side.UserId;
        booking.CancelledByRole = byCustomer ? ActorRoles.Customer : ActorRoles.Provider;
        booking.CancelReasonCodeId = reasonId;
        booking.CancelNote = note;
        booking.CancelPolicyCode = policy;
        booking.CancelCustomerCaused = byCustomer;
        booking.CancellationFee = fee > 0 ? fee : null;
        booking.NewPriceDueAt = null;
    }

    /// <summary>Prices still waiting for the customer can't be decided on a cancelled booking.</summary>
    private async Task WithdrawWaitingPricesAsync(Booking booking, CancellationToken ct)
    {
        var waiting = await (from version in db.Set<QuoteVersion>()
                             join quote in db.Set<Quote>() on version.QuoteId equals quote.Id
                             where quote.BookingId == booking.Id && version.Status == QuoteVersionStatus.Submitted
                             select version)
            .ToListAsync(ct).ConfigureAwait(false);
        waiting.ForEach(v => v.Status = QuoteVersionStatus.Withdrawn);
    }

    private async Task<CancelPreview> PreviewOfAsync(Booking booking, CallerSide side, string language,
        CancellationToken ct)
    {
        if (!BookingStatuses.Cancellable.Contains(booking.Status))
        {
            return new CancelPreview(false, 0, false, null, null, null, null, []);
        }

        if (side.Caller != BookingCaller.Customer)
        {
            var lists = side.Caller == BookingCaller.CompanyAdmin
                ? new[] { ReasonLists.ProviderCancel, ReasonLists.CompanyMemberUnavailable }
                : [ReasonLists.ProviderCancel];
            return new CancelPreview(true, 0, false, ProviderPolicy, null, booking.EnRouteAt,
                ReasonLists.ProviderCancel, await ReasonsAsync(lists, language, ct).ConfigureAwait(false),
                "Your cancellation is recorded and reviewed by our team.");
        }

        var (fee, policy) = CustomerFee(booking);
        var feeText = fee <= 0 ? null
            : booking.BookingType == BookingType.Inspection
                ? $"An inspection fee of Rs. {fee:0.##} applies because the worker has already set off."
                : $"A visit fee of Rs. {fee:0.##} applies because the worker has already set off.";
        return new CancelPreview(true, fee, fee > 0, policy, feeText, booking.EnRouteAt, ReasonLists.CustomerCancel,
            await ReasonsAsync([ReasonLists.CustomerCancel], language, ct).ConfigureAwait(false));
    }

    private async Task<List<CancelReasonOption>> ReasonsAsync(string[] lists, string language, CancellationToken ct)
    {
        var rows = await db.Set<ReasonCode>().AsNoTracking()
            .Where(r => lists.Contains(r.ListCode) && r.IsActive)
            .OrderBy(r => r.ListCode).ThenBy(r => r.SortOrder)
            .Select(r => new { r.Code, r.LabelEn, r.LabelNe, r.RequiresText, r.ListCode })
            .ToListAsync(ct).ConfigureAwait(false);
        return rows.Select(r => new CancelReasonOption(r.Code,
                LocalText.Pick(language, r.LabelEn, r.LabelNe) ?? r.Code, r.RequiresText, r.ListCode))
            .ToList();
    }

    /// <summary>The reason must come from the caller's list; "other"-type reasons need a few words.</summary>
    private async Task<ReasonCode> ReasonAsync(CancelBookingRequest input, CallerSide side, CancellationToken ct)
    {
        string[] lists = side.Caller switch
        {
            BookingCaller.Customer => [ReasonLists.CustomerCancel],
            BookingCaller.CompanyAdmin => [ReasonLists.ProviderCancel, ReasonLists.CompanyMemberUnavailable],
            _ => [ReasonLists.ProviderCancel],
        };
        var reason = await db.Set<ReasonCode>().AsNoTracking()
                         .Where(r => lists.Contains(r.ListCode) && r.Code == input.ReasonCode && r.IsActive)
                         .OrderBy(r => r.ListCode == ReasonLists.CompanyMemberUnavailable)
                         .FirstOrDefaultAsync(ct).ConfigureAwait(false)
                     ?? throw FieldErrors.Invalid("reasonCode", "INVALID_VALUE",
                         "Please choose a reason from the list.");
        if (reason.RequiresText && string.IsNullOrWhiteSpace(input.Note))
        {
            throw FieldErrors.Invalid("note", "REQUIRED", "Please say a few words about the reason.");
        }

        return reason;
    }

    private static void CheckFeeField(CancelBookingRequest input, CallerSide side)
    {
        if (side.Caller == BookingCaller.Customer && input.ExpectedFee is null)
        {
            throw FieldErrors.Invalid("expectedFee", "REQUIRED", "Send the fee shown in the cancel preview.");
        }

        if (side.Caller != BookingCaller.Customer && input.ExpectedFee is not null)
        {
            throw FieldErrors.Invalid("expectedFee", "NOT_ALLOWED", "Providers don't pay a cancellation fee.");
        }
    }

    // ---------- who is asking ----------

    /// <summary>
    /// The customer, or the provider side (individual worker or company admin, also while suspended). Company members
    /// can't cancel; they ask their company admin.
    /// </summary>
    private async Task<CallerSide> SideAsync(CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        if (currentUser.Role == nameof(RoleId.Customer))
        {
            return new CallerSide(BookingCaller.Customer, userId, null);
        }

        if (currentUser.Role is nameof(RoleId.IndividualWorker) or nameof(RoleId.CompanyAdmin))
        {
            var provider = await providers.FindMyProviderAsync(ct).ConfigureAwait(false);
            var caller = provider.Type == ProviderType.Company
                ? BookingCaller.CompanyAdmin
                : BookingCaller.IndividualWorker;
            return new CallerSide(caller, userId, provider);
        }

        throw new AppException(ErrorKind.Forbidden, ErrorCodes.Forbidden,
            "Only the customer or the provider can cancel. Team members ask their company admin.");
    }

    private async Task<Booking> FindAsync(Guid bookingId, CallerSide side, CancellationToken ct)
    {
        var booking = await db.Set<Booking>().AsNoTracking().FirstOrDefaultAsync(b => b.PublicId == bookingId, ct)
            .ConfigureAwait(false);
        if (side.Provider is null)
        {
            return booking is not null && booking.CustomerUserId == side.UserId
                ? booking
                : throw AppException.NotFound();
        }

        if (booking is not null && booking.ProviderId == side.Provider.Id)
        {
            return booking;
        }

        throw side.Caller == BookingCaller.CompanyAdmin
            ? await companies.DenyOtherCompanyAsync("Booking", bookingId, ct).ConfigureAwait(false)
            : AppException.NotFound();
    }

    private sealed record CallerSide(BookingCaller Caller, long UserId, Provider? Provider);
}
