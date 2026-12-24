using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Application.Trust.Contracts;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Payments;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Quotes;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Application.Trust;

/// <summary>
/// Bookings as admins see them (§8): list with non-personal filters, free-text search, detail (no chat), cancel
/// with a reason, and manual completion after the follow-up wait (D-015).
/// </summary>
public sealed class AdminBookingService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    IBookingCalendar calendar,
    AuditTrail audit,
    BookingCancellationService cancellations,
    BookingWorkService work,
    Microsoft.Extensions.Options.IOptions<Operations.Settings.RuleOptions> rules)
{
    /// <summary>
    /// How long submitted work waits for the customer before an admin may complete it (setting
    /// <c>completion.followup-hours</c>, D-119).
    /// </summary>
    private int FollowUpHours => rules.Value.CompletionFollowUpHours;

    public const string ManualCompleteNotAllowed = "MANUAL_COMPLETE_NOT_ALLOWED";
    public const string FollowUpCaseRequired = "FOLLOW_UP_CASE_REQUIRED";
    public const string ChatNote = "Chat is available inside a dispute or complaint case.";

    private static readonly CaseStatus[] OpenCase = [CaseStatus.Open, CaseStatus.UnderReview, CaseStatus.AwaitingInformation];

    // ---------- list and search ----------

    public async Task<AdminBookingList> ListAsync(AdminBookingFilter filter, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var now = clock.UtcNow.UtcDateTime;
        var bookings = db.Set<Booking>().AsNoTracking();
        if (filter.Status.Count > 0)
        {
            bookings = bookings.Where(b => filter.Status.Contains(b.Status));
        }

        if (filter.Type.Count > 0)
        {
            bookings = bookings.Where(b => filter.Type.Contains(b.BookingType));
        }

        if (filter.ServiceId is { } serviceId)
        {
            bookings = bookings.Where(b => b.ServiceId == serviceId);
        }

        if (filter.CategoryId is { } categoryId)
        {
            bookings = bookings.Where(b => db.Set<Service>().Any(s => s.Id == b.ServiceId && s.CategoryId == categoryId));
        }

        if (filter.WardId is { } wardId)
        {
            bookings = bookings.Where(b => b.WardId == wardId);
        }

        if (filter.MunicipalityId is { } municipalityId)
        {
            bookings = bookings.Where(b => db.Set<Ward>().Any(w => w.Id == b.WardId && w.MunicipalityId == municipalityId));
        }

        if (filter.ProviderType is { } providerType)
        {
            bookings = bookings.Where(b => db.Set<Provider>().Any(p => p.Id == b.ProviderId && p.Type == providerType));
        }

        if (filter.PaymentMethod is { } method)
        {
            bookings = bookings.Where(b => b.PaymentMethod == method);
        }

        // Dates are Kathmandu days: from the start of the first day to the end of the last.
        if (Start(filter.CreatedFrom) is { } createdFrom)
        {
            bookings = bookings.Where(b => b.CreatedAt >= createdFrom);
        }

        if (End(filter.CreatedTo) is { } createdTo)
        {
            bookings = bookings.Where(b => b.CreatedAt < createdTo);
        }

        if (Start(filter.ScheduledFrom) is { } scheduledFrom)
        {
            bookings = bookings.Where(b => b.SlotStart >= scheduledFrom);
        }

        if (End(filter.ScheduledTo) is { } scheduledTo)
        {
            bookings = bookings.Where(b => b.SlotStart < scheduledTo);
        }

        if (Start(filter.CompletedFrom) is { } completedFrom)
        {
            bookings = bookings.Where(b => b.CompletedAt >= completedFrom);
        }

        if (End(filter.CompletedTo) is { } completedTo)
        {
            bookings = bookings.Where(b => b.CompletedAt < completedTo);
        }

        if (Start(filter.CancelledFrom) is { } cancelledFrom)
        {
            bookings = bookings.Where(b => b.CancelledAt >= cancelledFrom);
        }

        if (End(filter.CancelledTo) is { } cancelledTo)
        {
            bookings = bookings.Where(b => b.CancelledAt < cancelledTo);
        }

        if (filter.AwaitingConfirmationHours is { } hours)
        {
            var before = now.AddHours(-hours);
            bookings = bookings.Where(b => b.Status == BookingStatus.WorkSubmitted && b.WorkSubmittedAt <= before);
        }

        if (filter.UnassignedWithinHours is { } within)
        {
            var until = now.AddHours(within);
            bookings = bookings.Where(b =>
                (b.Status == BookingStatus.Accepted || b.Status == BookingStatus.QuotationApproved)
                && b.SlotStart <= until
                && db.Set<Provider>().Any(p => p.Id == b.ProviderId && p.Type == ProviderType.Company)
                && !db.Set<BookingAssignment>().Any(a => a.BookingId == b.Id && a.IsActive && a.MemberUserId != null));
        }

        if (filter.HasOpenCase is { } hasCase)
        {
            bookings = bookings.Where(b => db.Set<SupportCase>().Any(c => c.BookingId == b.Id && OpenCase.Contains(c.Status)) == hasCase);
        }

        if (filter.UnpaidCancellationFee is { } unpaidFee)
        {
            bookings = bookings.Where(b => db.Set<Payment>().Any(p => p.BookingId == b.Id
                                                                      && p.Purpose == PaymentPurpose.CancellationFee
                                                                      && p.Status == PaymentStatus.Pending) == unpaidFee);
        }

        if (filter.Active is { } active)
        {
            bookings = bookings.Where(b => BookingStatuses.Active.Contains(b.Status) == active);
        }

        bookings = filter.Sort switch
        {
            "createdAtUtc:asc" => bookings.OrderBy(b => b.CreatedAt).ThenBy(b => b.Id),
            "slotStartUtc:asc" => bookings.OrderBy(b => b.SlotStart).ThenBy(b => b.Id),
            "slotStartUtc:desc" => bookings.OrderByDescending(b => b.SlotStart).ThenByDescending(b => b.Id),
            "completedAtUtc:asc" => bookings.OrderBy(b => b.CompletedAt).ThenBy(b => b.Id),
            "completedAtUtc:desc" => bookings.OrderByDescending(b => b.CompletedAt).ThenByDescending(b => b.Id),
            _ => bookings.OrderByDescending(b => b.CreatedAt).ThenByDescending(b => b.Id),
        };
        return await PageAsync(bookings, filter.Page, filter.PageSize, ct).ConfigureAwait(false);
    }

    /// <summary>Booking number, customer or provider name, or the customer's phone (any format or last digits).</summary>
    public async Task<AdminBookingList> SearchAsync(BookingSearchRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var text = request.Q!.Trim();
        var bookings = db.Set<Booking>().AsNoTracking();
        if (request.Filters?.Status is { Count: > 0 } statusNames)
        {
            var statuses = statusNames.Select(Enum.Parse<BookingStatus>).ToList();
            bookings = bookings.Where(b => statuses.Contains(b.Status));
        }

        var phone = PhoneNumber.TryNormalise(text, out var e164) ? e164 : null;
        var compact = text.Replace(" ", "", StringComparison.Ordinal).Replace("-", "", StringComparison.Ordinal);
        var digits = compact.Length >= 3 && compact.All(char.IsAsciiDigit) ? compact : null;
        var number = text.ToUpperInvariant();
        bookings = bookings.Where(b =>
            b.BookingNumber == number || b.BookingNumber.Contains(number)
            || db.Set<User>().Any(u => u.Id == b.CustomerUserId
                                       && ((u.FullName != null && u.FullName.Contains(text))
                                           || (phone != null && u.PhoneNumber == phone)
                                           || (digits != null && u.PhoneNumber != null && u.PhoneNumber.Contains(digits))))
            || db.Set<Provider>().Any(p => p.Id == b.ProviderId && p.DisplayName.Contains(text)));
        return await PageAsync(bookings.OrderByDescending(b => b.CreatedAt).ThenByDescending(b => b.Id),
            request.Page ?? 1, request.PageSize ?? 20, ct).ConfigureAwait(false);
    }

    private async Task<AdminBookingList> PageAsync(IQueryable<Booking> bookings, int page, int size, CancellationToken ct)
    {
        var total = await bookings.CountAsync(ct).ConfigureAwait(false);
        var rows = await bookings.Skip((page - 1) * size).Take(size)
            .Select(b => new
            {
                b.PublicId, b.BookingNumber, b.BookingType, b.SlotStart, b.CreatedAt, b.Status, b.PaymentMethod,
                Total = b.FinalAmount ?? b.EstimatedTotal,
                Service = db.Set<Service>().Where(s => s.Id == b.ServiceId).Select(s => s.NameEn).FirstOrDefault(),
                Customer = db.Set<User>().Where(u => u.Id == b.CustomerUserId).Select(u => u.FullName).FirstOrDefault(),
                Provider = db.Set<Provider>().Where(p => p.Id == b.ProviderId).Select(p => p.DisplayName).FirstOrDefault(),
                Member = (from a in db.Set<BookingAssignment>()
                          join u in db.Set<User>() on a.MemberUserId equals u.Id
                          where a.BookingId == b.Id
                          orderby a.IsActive descending, a.Id descending
                          select u.FullName).FirstOrDefault(),
                PaymentStatus = db.Set<Payment>()
                    .Where(p => p.BookingId == b.Id && p.Purpose == PaymentPurpose.BookingPayment)
                    .OrderByDescending(p => p.Id).Select(p => (PaymentStatus?)p.Status).FirstOrDefault(),
                HasOpenCase = db.Set<SupportCase>().Any(c => c.BookingId == b.Id && OpenCase.Contains(c.Status)),
            })
            .ToListAsync(ct).ConfigureAwait(false);
        var items = rows.Select(r => new AdminBookingItem(r.PublicId, r.BookingNumber, r.BookingType.ToString(),
            r.Service ?? "", ShortName(r.Customer), r.Provider ?? "", ShortName(r.Member), r.SlotStart, r.CreatedAt,
            r.Status.ToString(), r.Total, r.PaymentMethod.ToString(), r.PaymentStatus?.ToString(), r.HasOpenCase)).ToList();
        return new AdminBookingList(items, page, size, total);
    }

    // ---------- detail ----------

    public async Task<AdminBookingDetail> DetailAsync(Guid id, StaffView view, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(view);
        var booking = await db.Set<Booking>().AsNoTracking().FirstOrDefaultAsync(b => b.PublicId == id, ct)
                          .ConfigureAwait(false)
                      ?? throw AppException.NotFound();
        var now = clock.UtcNow.UtcDateTime;
        var service = await db.Set<Service>().AsNoTracking().Where(s => s.Id == booking.ServiceId).Select(s => s.NameEn)
            .FirstAsync(ct).ConfigureAwait(false);
        var customer = await db.Set<User>().AsNoTracking().Where(u => u.Id == booking.CustomerUserId)
            .Select(u => new { u.PublicId, u.FullName, u.PhoneNumber }).FirstAsync(ct).ConfigureAwait(false);
        var area = await (from w in db.Set<Ward>().AsNoTracking()
                          join m in db.Set<Municipality>().AsNoTracking() on w.MunicipalityId equals m.Id
                          where w.Id == booking.WardId
                          select new { m.NameEn, w.WardNo }).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        var provider = await db.Set<Provider>().AsNoTracking().Where(p => p.Id == booking.ProviderId)
            .Select(p => new AdminBookingProvider(p.PublicId, p.DisplayName, p.Type.ToString(), p.Status.ToString()))
            .FirstAsync(ct).ConfigureAwait(false);
        var assignments = await (from a in db.Set<BookingAssignment>().AsNoTracking()
                                 join u in db.Set<User>().AsNoTracking() on a.MemberUserId equals u.Id into us
                                 from u in us.DefaultIfEmpty()
                                 where a.BookingId == booking.Id
                                 orderby a.Id
                                 select new { Name = u == null ? null : u.FullName, a.AssignedAt, a.IsActive, a.EndedAt, a.EndReason })
            .ToListAsync(ct).ConfigureAwait(false);

        // The address is shown only once the provider has accepted (FR-ADM-004, privacy).
        var showAddress = booking.AcceptedAt is not null;
        var parties = new AdminBookingParties(
            new AdminBookingCustomer(customer.PublicId, customer.FullName, PhoneMask.Mask(customer.PhoneNumber),
                area is null ? null : $"{area.NameEn}-{area.WardNo}", showAddress ? booking.AddressText : null),
            provider,
            assignments.Select(a => new AdminAssignmentView(a.Name, a.AssignedAt, a.IsActive, a.EndedAt,
                a.EndReason?.ToString())).ToList());

        var timeline = await TimelineAsync(db, booking.Id, ct).ConfigureAwait(false);
        var quotes = await QuotesAsync(db, booking.Id, ct).ConfigureAwait(false);
        var payments = view.Payments ? await PaymentsAsync(db, booking.Id, ct).ConfigureAwait(false) : null;
        var cancellation = await CancellationAsync(db, booking, ct).ConfigureAwait(false);

        var cases = await db.Set<SupportCase>().AsNoTracking().Where(c => c.BookingId == booking.Id).OrderBy(c => c.Id)
            .Select(c => new { c.PublicId, c.CaseNumber, c.Type, c.Status }).ToListAsync(ct).ConfigureAwait(false);
        var parent = booking.ParentBookingId is { } parentId
            ? await db.Set<Booking>().AsNoTracking().Where(b => b.Id == parentId)
                .Select(b => new RelatedBooking(b.PublicId, b.BookingNumber, b.Status.ToString())).FirstOrDefaultAsync(ct)
                .ConfigureAwait(false)
            : null;
        var followUps = await db.Set<Booking>().AsNoTracking().Where(b => b.ParentBookingId == booking.Id)
            .Select(b => new RelatedBooking(b.PublicId, b.BookingNumber, b.Status.ToString())).ToListAsync(ct)
            .ConfigureAwait(false);
        var reviews = await db.Set<Review>().AsNoTracking().Where(r => r.BookingId == booking.Id)
            .Select(r => new RelatedReview(r.PublicId, r.Rating, r.HiddenAt != null)).ToListAsync(ct).ConfigureAwait(false);
        IReadOnlyList<FlagItem>? flags = null;
        if (view.Fraud)
        {
            flags = (await db.Set<FraudFlag>().AsNoTracking().Where(f => f.BookingId == booking.Id).OrderBy(f => f.Id)
                    .ToListAsync(ct).ConfigureAwait(false))
                .Select(f => new FlagItem(f.PublicId, f.FlagType, f.Source.ToString(), f.Severity.ToString(),
                    f.Status.ToString(), f.Note, f.CreatedAt)).ToList();
        }

        var photos = await db.Set<BookingFile>().AsNoTracking().Where(f => f.BookingId == booking.Id).OrderBy(f => f.Id)
            .Select(f => new { f.FileId, f.Kind }).ToListAsync(ct).ConfigureAwait(false);

        await audit.RecordNowAsync("booking.view", nameof(Booking), booking.PublicId.ToString(),
            currentUser.RequireUserId(), currentUser.StaffRole(), new { payments = view.Payments }, ct).ConfigureAwait(false);
        return new AdminBookingDetail(booking.PublicId, booking.BookingNumber, booking.BookingType.ToString(),
            booking.Status.ToString(), service, booking.CreatedAt, booking.SlotStart, booking.SlotEnd, booking.Description,
            parties,
            timeline,
            quotes,
            new AdminPrice(booking.Quantity, booking.UnitPrice, booking.VisitFee, booking.InspectionFee,
                booking.EstimatedTotal, booking.FinalAmount, booking.CommissionPercent),
            payments, cancellation, booking.CompletionMethod?.ToString(),
            booking.CompletedAt?.AddDays(BookingProblemService.DisputeWindowDays),
            new AdminBookingRelated(
                cases.Select(c => new RelatedCase(c.PublicId, c.CaseNumber, c.Type.ToString(), c.Status.ToString())).ToList(),
                parent, followUps, reviews, flags),
            photos.Select(p => new AdminBookingPhoto(p.FileId, p.Kind.ToString())).ToList(),
            ChatNote,
            AllowedActions(booking, view, now),
            Concurrency.ETag(booking.RowVersion));
    }

    // ---------- booking evidence, shared with the case screens ----------

    internal static async Task<List<AdminTimelineItem>> TimelineAsync(IAppDbContext db, long bookingId, CancellationToken ct)
    {
        var rows = await (from h in db.Set<BookingStatusChange>().AsNoTracking()
                          join r in db.Set<ReasonCode>().AsNoTracking() on h.ReasonCodeId equals r.Id into rs
                          from r in rs.DefaultIfEmpty()
                          where h.BookingId == bookingId
                          orderby h.OccurredAt, h.Id
                          select new { h.FromStatus, h.ToStatus, h.Action, h.ActorRole, Reason = r == null ? null : r.Code, h.Note, h.OccurredAt })
            .ToListAsync(ct).ConfigureAwait(false);
        return rows.Select(t => new AdminTimelineItem(t.FromStatus?.ToString(), t.ToStatus.ToString(), t.Action,
            t.ActorRole, t.Reason, t.Note, t.OccurredAt)).ToList();
    }

    internal static async Task<List<AdminQuote>> QuotesAsync(IAppDbContext db, long bookingId, CancellationToken ct)
    {
        var quoteRows = await (from q in db.Set<Quote>().AsNoTracking()
                               join v in db.Set<QuoteVersion>().AsNoTracking() on q.Id equals v.QuoteId
                               where q.BookingId == bookingId
                               orderby q.Id, v.VersionNo
                               select new { q.PublicId, q.Purpose, v.VersionNo, v.Status, v.Total, v.SubmittedAt, v.DecidedAt })
            .ToListAsync(ct).ConfigureAwait(false);
        return quoteRows.GroupBy(q => new { q.PublicId, q.Purpose })
            .Select(g => new AdminQuote(g.Key.PublicId, g.Key.Purpose.ToString(),
                g.Select(v => new AdminQuoteVersion(v.VersionNo, v.Status.ToString(), v.Total, v.SubmittedAt, v.DecidedAt)).ToList()))
            .ToList();
    }

    internal static async Task<List<AdminPaymentItem>> PaymentsAsync(IAppDbContext db, long bookingId, CancellationToken ct) =>
        (await db.Set<Payment>().AsNoTracking().Where(p => p.BookingId == bookingId).OrderBy(p => p.Id)
            .ToListAsync(ct).ConfigureAwait(false))
        .Select(p => new AdminPaymentItem(p.PublicId, p.Purpose.ToString(), p.Method.ToString(), p.Status.ToString(),
            p.Amount, p.CashRecordedAmount, p.CustomerConfirmedAmount, p.ReceiptNumber))
        .ToList();

    internal static async Task<AdminCancellation?> CancellationAsync(IAppDbContext db, Booking booking, CancellationToken ct)
    {
        if (booking.CancelledAt is not { } cancelledAt)
        {
            return null;
        }

        var reason = await db.Set<ReasonCode>().AsNoTracking().Where(r => r.Id == booking.CancelReasonCodeId)
            .Select(r => r.Code).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        return new AdminCancellation(cancelledAt, booking.CancelledByRole, reason, booking.CancelNote,
            booking.CancelCustomerCaused, booking.CancellationFee, booking.CancelPolicyCode);
    }

    // ---------- actions ----------

    /// <summary>
    /// POST /admin/bookings/{id}/cancel. Allowed until work starts. Once the worker has set off the admin says
    /// whether the customer caused it; only then is the visit (or inspection) fee due.
    /// </summary>
    public async Task<AdminCancelled> CancelAsync(Guid id, AdminCancelRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var callerId = currentUser.RequireUserId();
        var key = await KeyAsync(id, ct).ConfigureAwait(false);
        var reason = await AdminPeople.ReasonAsync(db, ReasonLists.AdminCancel, input.Reason?.Code, ct).ConfigureAwait(false);
        var note = input.Reason!.Text!.Trim();
        Booking? booking = null;
        await InTransactionAsync(key.ProviderId, async (now, token) =>
        {
            booking = await db.Set<Booking>().FirstAsync(b => b.Id == key.Id, token).ConfigureAwait(false);
            await db.Entry(booking).ReloadAsync(token).ConfigureAwait(false);
            if (!BookingStatuses.Cancellable.Contains(booking.Status))
            {
                throw BookingErrors.InvalidState(booking.Status, [],
                    booking.Status is BookingStatus.InProgress or BookingStatus.WorkSubmitted
                        ? "Work has already started. Use a dispute instead."
                        : "This booking can't be cancelled now.");
            }

            var travelled = booking.EnRouteAt is not null;
            if (travelled && input.CustomerCaused is null)
            {
                throw FieldErrors.Invalid("customerCaused", "REQUIRED",
                    "The worker has set off: say whether the customer caused the cancellation.");
            }

            var customerCaused = travelled && input.CustomerCaused == true;
            await cancellations.CancelByStaffAsync(booking, reason.Id, note, customerCaused, callerId, ActorRoles.Admin,
                now, token).ConfigureAwait(false);
            audit.Add("booking.cancel", nameof(Booking), booking.PublicId.ToString(), callerId, currentUser.StaffRole(),
                after: new { status = "Cancelled", reasonCode = reason.Code, customerCaused, fee = booking.CancellationFee ?? 0 },
                note: note);
        }, ct).ConfigureAwait(false);
        var fee = booking!.CancellationFee ?? 0;
        return new AdminCancelled(booking.PublicId, booking.BookingNumber, booking.Status.ToString(), fee, fee > 0, []);
    }

    /// <summary>
    /// POST /admin/bookings/{id}/complete-manual: submitted work the customer has not confirmed for the follow-up
    /// wait, with this booking's follow-up case as the record of why (D-015, FR-DSP-011).
    /// </summary>
    public async Task<ManuallyCompleted> CompleteManualAsync(Guid id, CompleteManualRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var callerId = currentUser.RequireUserId();
        var key = await KeyAsync(id, ct).ConfigureAwait(false);
        var note = input.Reason!.Text!.Trim();
        Booking? booking = null;
        await InTransactionAsync(key.ProviderId, async (now, token) =>
        {
            booking = await db.Set<Booking>().FirstAsync(b => b.Id == key.Id, token).ConfigureAwait(false);
            await db.Entry(booking).ReloadAsync(token).ConfigureAwait(false);
            if (!CanCompleteManually(booking, now))
            {
                throw new AppException(ErrorKind.Conflict, ManualCompleteNotAllowed,
                        $"Only submitted work that has waited {FollowUpHours} hours without a dispute can be completed by an admin.")
                    .WithDetail("currentStatus", booking.Status.ToString())
                    .WithDetail("followUpHours", FollowUpHours);
            }

            var followUp = await db.Set<SupportCase>().AsNoTracking()
                .FirstOrDefaultAsync(c => c.PublicId == input.FollowUpCaseId && c.BookingId == booking.Id
                                          && c.Type == CaseType.CompletionFollowUp, token).ConfigureAwait(false)
                           ?? throw new AppException(ErrorKind.BusinessRule, FollowUpCaseRequired,
                               "Choose this booking's completion follow-up case.").WithDetail("field", "followUpCaseId");
            await work.CompleteByStaffAsync(booking, callerId, ActorRoles.Admin, note, now, token).ConfigureAwait(false);
            audit.Add("booking.complete-manual", nameof(Booking), booking.PublicId.ToString(), callerId,
                currentUser.StaffRole(),
                after: new { status = "Completed", completionMethod = "AdminManual", followUpCase = followUp.CaseNumber, booking.FinalAmount },
                note: note);
        }, ct).ConfigureAwait(false);
        return new ManuallyCompleted(booking!.PublicId, booking.BookingNumber, booking.Status.ToString(),
            nameof(CompletionMethod.AdminManual), booking.FinalAmount, []);
    }

    // ---------- helpers ----------

    private bool CanCompleteManually(Booking booking, DateTime now) =>
        booking.Status == BookingStatus.WorkSubmitted && !booking.HasOpenDispute
        && booking.WorkSubmittedAt is { } submitted && submitted.AddHours(FollowUpHours) <= now;

    private List<string> AllowedActions(Booking booking, StaffView view, DateTime now)
    {
        var actions = new List<string>();
        if (view.CancelBookings && BookingStatuses.Cancellable.Contains(booking.Status))
        {
            actions.Add("cancel");
        }

        if (view.CompleteManual && CanCompleteManually(booking, now))
        {
            actions.Add("completeManual");
        }

        return actions;
    }

    private sealed record BookingKey(long Id, long ProviderId);

    private async Task<BookingKey> KeyAsync(Guid id, CancellationToken ct) =>
        await db.Set<Booking>().AsNoTracking().Where(b => b.PublicId == id)
            .Select(b => new BookingKey(b.Id, b.ProviderId)).FirstOrDefaultAsync(ct).ConfigureAwait(false)
        ?? throw AppException.NotFound();

    private async Task InTransactionAsync(long providerId, Func<DateTime, CancellationToken, Task> step, CancellationToken ct)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async token =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(token).ConfigureAwait(false);
            await calendar.LockProviderAsync(providerId, token).ConfigureAwait(false);
            await step(clock.UtcNow.UtcDateTime, token).ConfigureAwait(false);
            await db.SaveChangesOrFailIfChangedAsync(token).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(token).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
    }

    private static DateTime? Start(DateOnly? day) => day is { } d ? NepalCalendar.StartOfDayUtc(d) : null;

    private static DateTime? End(DateOnly? day) => day is { } d ? NepalCalendar.StartOfDayUtc(d.AddDays(1)) : null;

    /// <summary>"Sita Sharma" becomes "Sita S." in lists.</summary>
    internal static string? ShortName(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
        {
            return null;
        }

        var parts = fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 1 ? parts[0] : $"{parts[0]} {parts[^1][0]}.";
    }
}
