using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Bookings.Contracts;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Companies;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Application.Quotes;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Payments;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Quotes;

namespace WorkerMarketplace.Application.Bookings;

/// <summary>
/// Jobs as the provider side sees them: the worker's own list, the company inbox and one job's details.
/// Lists never show the street, the pin or a phone number; details show them only once the job is accepted.
/// Company members (and company admins in their own job list) see the jobs assigned to them.
/// </summary>
public sealed class ProviderJobQueries(
    IAppDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    CurrentProviderLookup providers,
    CurrentCompanyLookup companies,
    BookingLookups lookups,
    JobRequestQueries jobRequestQueries)
{
    public const string Inbox = "inbox";
    public const string Today = "today";
    public const string Upcoming = "upcoming";
    public const string Past = "past";
    public const string New = "new";
    public const string NeedsAction = "needs-action";
    public const string Active = "active";

    /// <summary>GET /provider/jobs?view=inbox|today|upcoming|past.</summary>
    public async Task<JobList> ListMyJobsAsync(string? view, string? cursor, int? limit, string language,
        CancellationToken ct)
    {
        var chosen = view ?? Inbox;
        if (chosen is not (Inbox or Today or Upcoming or Past))
        {
            throw FieldErrors.Invalid("view", "INVALID_VALUE");
        }

        var (provider, membership) = await providers.FindMyWorkplaceAsync(ct).ConfigureAwait(false);
        var caller = CallerOf(membership);

        // Company admins answer requests in the company inbox; members never see requests.
        if (membership is not null && chosen == Inbox)
        {
            throw new AppException(ErrorKind.Forbidden, ErrorCodes.Forbidden,
                "Company requests are answered in the company inbox.");
        }

        var today = NepalCalendar.Today(clock);
        var startOfToday = NepalCalendar.StartOfDayUtc(today);
        var startOfTomorrow = startOfToday.AddDays(1);
        var ours = db.Set<Booking>().Where(b => b.ProviderId == provider.Id);
        var mine = membership is null
            ? ours
            : lookups.AssignedToMember(ours, membership.UserId, includePast: chosen == Past);
        var (query, order) = chosen switch
        {
            // A suspended provider gets no new requests, but keeps the jobs already accepted.
            Inbox => (mine.Where(b => b.Status == BookingStatus.Requested
                                      && provider.Status == ProviderStatus.Approved), BookingOrder.AnswerDueFirst),
            Today => (mine.Where(b => EF.Constant(BookingStatuses.HoldingTime).Contains(b.Status)
                                      && b.SlotStart >= startOfToday && b.SlotStart < startOfTomorrow),
                BookingOrder.SoonestFirst),
            Upcoming => (mine.Where(b => EF.Constant(BookingStatuses.HoldingTime).Contains(b.Status)
                                         && b.SlotStart >= startOfTomorrow), BookingOrder.SoonestFirst),
            _ => (mine.Where(b => EF.Constant(BookingStatuses.ProviderPast).Contains(b.Status)), BookingOrder.LatestFirst),
        };

        var (page, nextCursor) = await BookingLookups.PageAsync(query, order, cursor, limit, ct).ConfigureAwait(false);
        var items = await ItemsAsync(page, caller, language, ct).ConfigureAwait(false);
        var jobRequests = chosen == Inbox && cursor is null
            ? await jobRequestQueries.OpenForAsync(provider, language, ct).ConfigureAwait(false)
            : null;
        return new JobList(items, nextCursor, membership?.IsOnDuty ?? provider.IsOnDuty, jobRequests);
    }

    /// <summary>GET /company/jobs?view=new|needs-action|active|past (company admins).</summary>
    public async Task<JobList> ListCompanyJobsAsync(string? view, string? cursor, int? limit, string language,
        CancellationToken ct)
    {
        var company = await companies.FindMyCompanyAsync(ct).ConfigureAwait(false);
        var ours = db.Set<Booking>().Where(b => b.ProviderId == company.Id);
        var waiting = lookups.WaitingForMember(ours);
        var flaggedJobs = lookups.WithOpenExtraWorkFlag(ours);
        var (query, order) = (view ?? New) switch
        {
            New => (ours.Where(b => b.Status == BookingStatus.Requested), BookingOrder.AnswerDueFirst),
            NeedsAction => (ours.Where(b => waiting.Any(w => w.Id == b.Id) || flaggedJobs.Any(f => f.Id == b.Id)),
                BookingOrder.SoonestFirst),
            Active => (ours.Where(b => EF.Constant(BookingStatuses.Active).Contains(b.Status)
                                       && b.Status != BookingStatus.Requested
                                       && !waiting.Any(w => w.Id == b.Id)
                                       && !flaggedJobs.Any(f => f.Id == b.Id)),
                BookingOrder.SoonestFirst),
            Past => (ours.Where(b => EF.Constant(BookingStatuses.ProviderPast).Contains(b.Status)), BookingOrder.LatestFirst),
            _ => throw FieldErrors.Invalid("view", "INVALID_VALUE"),
        };

        var (page, nextCursor) = await BookingLookups.PageAsync(query, order, cursor, limit, ct).ConfigureAwait(false);
        var items = await ItemsAsync(page, BookingCaller.CompanyAdmin, language, ct).ConfigureAwait(false);
        var jobRequests = (view ?? New) == New && cursor is null
            ? await jobRequestQueries.OpenForAsync(company, language, ct).ConfigureAwait(false)
            : null;
        return new JobList(items, nextCursor, JobRequests: jobRequests);
    }

    /// <summary>GET /provider/jobs/{bookingId}.</summary>
    public async Task<ProviderJobDetail> GetJobAsync(Guid bookingId, string language, CancellationToken ct)
    {
        var (provider, membership) = await providers.FindMyWorkplaceAsync(ct).ConfigureAwait(false);
        var caller = CallerOf(membership);
        var ours = db.Set<Booking>().AsNoTracking().Where(b => b.PublicId == bookingId && b.ProviderId == provider.Id);
        if (caller == BookingCaller.CompanyMember)
        {
            ours = lookups.AssignedToMember(ours, membership!.UserId, includePast: true);
        }

        var booking = await ours.FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (booking is null)
        {
            throw caller == BookingCaller.CompanyAdmin
                ? await companies.DenyOtherCompanyAsync("Booking", bookingId, ct).ConfigureAwait(false)
                : AppException.NotFound();
        }

        var now = clock.UtcNow.UtcDateTime;
        var services = await lookups.ServicesAsync([booking.ServiceId], language, ct).ConfigureAwait(false);
        var areas = await lookups.AreasAsync([booking.WardId], language, ct).ConfigureAwait(false);
        var firstNames = await lookups.FirstNamesAsync([booking.CustomerUserId], ct).ConfigureAwait(false);
        var phone = BookingStatuses.ShowsPhones(booking.Status)
            ? await lookups.PhoneOfAsync(booking.CustomerUserId, ct).ConfigureAwait(false)
            : null;
        var photos = await lookups.PhotosAsync(booking.Id, ct).ConfigureAwait(false);
        var cancellation = await lookups.CancellationAsync(booking, language, ct).ConfigureAwait(false);
        var members = await lookups.MembersAsync([booking.Id], ct).ConfigureAwait(false);
        (long UserId, MemberRef Ref)? assigned = members.TryGetValue(booking.Id, out var found) ? found : null;
        var member = assigned?.Ref;
        var assignedToCaller = assigned?.UserId == currentUser.RequireUserId();

        // The street and landmark are shown once the job has been accepted (§0.5). The map pin only inside the
        // contact window, like phone numbers: gone again once the job is completed, cancelled or disputed (D-102).
        var area = areas[booking.WardId];
        var accepted = booking.AcceptedAt is not null;
        var showsPin = accepted && BookingStatuses.ShowsPhones(booking.Status);
        var address = new JobAddress(accepted ? booking.AddressText : null, area.Municipality, area.WardNo,
            showsPin ? booking.Latitude : null, showsPin ? booking.Longitude : null);

        return new ProviderJobDetail(
            booking.PublicId,
            booking.BookingNumber,
            booking.BookingType,
            booking.Status,
            AllowedActions.For(booking, caller, now, hasMember: member is not null, assignedToCaller),
            services[booking.ServiceId],
            booking.Quantity,
            booking.SlotStart,
            booking.SlotEnd,
            address,
            new JobCustomer(firstNames.GetValueOrDefault(booking.CustomerUserId), phone),
            booking.Description,
            photos,
            member,
            booking.AssignDueAt,
            AssignmentOverdue: IsAssignmentOverdue(booking, member is not null, now),
            PriceFor(booking, caller),
            booking.PaymentMethod,
            cancellation,
            booking.Status == BookingStatus.Requested ? booking.ResponseDueAt : null)
        {
            OpenExtraWorkFlags = caller == BookingCaller.IndividualWorker ? [] : await OpenFlagsAsync(booking.Id, ct)
                .ConfigureAwait(false),
            Payments = await JobPaymentsAsync(booking,
                caller == BookingCaller.IndividualWorker || assignedToCaller, ct).ConfigureAwait(false),
        };
    }

    /// <summary>
    /// What is owed on the job from hand-in (or a cancellation fee), with cash status, so the person doing the job
    /// can record cash (P-16, step 9.8). Before the items exist (handed in, not complete) they are worked out the same
    /// way completion will write them.
    /// </summary>
    private async Task<IReadOnlyList<JobPayment>> JobPaymentsAsync(Booking booking, bool doesTheJob,
        CancellationToken ct)
    {
        var handedIn = booking.Status is BookingStatus.WorkSubmitted or BookingStatus.Completed or BookingStatus.Disputed
            or BookingStatus.Refunded;
        if (!handedIn && booking.Status != BookingStatus.Cancelled)
        {
            return [];
        }

        var items = await db.Set<Payment>().AsNoTracking()
            .Where(p => p.BookingId == booking.Id && Payments.BookingCharges.LiveStatuses.Contains(p.Status))
            .OrderBy(p => p.Id).ToListAsync(ct).ConfigureAwait(false);
        var views = items.Select(i => (i.Purpose, i.Method, i.Status, i.Amount, i.CashRecordedAmount,
            i.CustomerConfirmedAmount)).ToList();
        if (booking.Status == BookingStatus.WorkSubmitted)
        {
            foreach (var (purpose, amount) in Payments.BookingCharges.DueOnCompletion(booking)
                         .Where(d => items.All(i => i.Purpose != d.Purpose)))
            {
                views.Add((purpose, booking.PaymentMethod, PaymentStatus.Pending, amount, null, null));
            }
        }

        return views.Select(v => new JobPayment(v.Purpose, v.Method, v.Status, v.Amount, v.CashRecordedAmount,
            v.CustomerConfirmedAmount,
            CanRecordCash: doesTheJob && !booking.HasOpenDispute && v.Method == PaymentMethod.Cash
                           && v.Status == PaymentStatus.Pending && v.CashRecordedAmount is null
                           && (v.Purpose == PaymentPurpose.CancellationFee
                               ? booking.Status == BookingStatus.Cancelled
                               : booking.Status is BookingStatus.WorkSubmitted or BookingStatus.Completed))).ToList();
    }

    /// <summary>
    /// A member's notes that extra work is needed which no price has answered yet, oldest first, so the company
    /// admin can see what to price (D-083).
    /// </summary>
    private async Task<IReadOnlyList<ExtraWorkNote>> OpenFlagsAsync(long bookingId, CancellationToken ct)
    {
        var flags = await db.Set<ExtraWorkFlag>().AsNoTracking()
            .Where(f => f.BookingId == bookingId && f.ResolvedAt == null)
            .OrderBy(f => f.Id)
            .Select(f => new { f.PublicId, f.Note, f.CreatedAt, f.FlaggedByUserId })
            .ToListAsync(ct).ConfigureAwait(false);
        var names = await lookups.FirstNamesAsync(flags.Select(f => f.FlaggedByUserId), ct).ConfigureAwait(false);
        return flags.Select(f => new ExtraWorkNote(f.PublicId, f.Note, names.GetValueOrDefault(f.FlaggedByUserId),
            DateTime.SpecifyKind(f.CreatedAt, DateTimeKind.Utc))).ToList();
    }

    private async Task<List<JobItem>> ItemsAsync(List<Booking> page, BookingCaller caller, string language,
        CancellationToken ct)
    {
        var services = await lookups.ServicesAsync(page.Select(b => b.ServiceId), language, ct).ConfigureAwait(false);
        var areas = await lookups.AreasAsync(page.Select(b => b.WardId), language, ct).ConfigureAwait(false);
        var firstNames = await lookups.FirstNamesAsync(page.Select(b => b.CustomerUserId), ct).ConfigureAwait(false);
        var members = await lookups.MembersAsync(page.Select(b => b.Id), ct).ConfigureAwait(false);
        var now = clock.UtcNow.UtcDateTime;
        var me = currentUser.RequireUserId();
        var isCompany = caller == BookingCaller.CompanyAdmin;
        var pageIds = page.Select(b => b.Id).ToList();
        var flagged = isCompany
            ? await lookups.WithOpenExtraWorkFlag(db.Set<Booking>().Where(b => pageIds.Contains(b.Id)))
                .Select(b => b.Id).ToListAsync(ct).ConfigureAwait(false)
            : [];
        return page.Select(b => new JobItem(
                "booking",
                b.PublicId,
                b.BookingNumber,
                b.BookingType,
                b.Status,
                b.InspectionOfferId is not null ? "SelectedInspectionOffer"
                : b.JobRequestId is not null ? "SelectedQuote"
                : "Direct",
                services[b.ServiceId],
                areas[b.WardId],
                new CustomerFirstName(firstNames.GetValueOrDefault(b.CustomerUserId)),
                b.SlotStart,
                b.FinalAmount ?? b.EstimatedTotal,
                b.Status == BookingStatus.Requested ? b.ResponseDueAt : null,
                VisitFeeToCollect: false,
                AllowedActions.For(b, caller, now, hasMember: members.ContainsKey(b.Id),
                    assignedToCaller: members.TryGetValue(b.Id, out var assigned) && assigned.UserId == me),
                members.TryGetValue(b.Id, out var member) ? member.Ref : null,
                NeedsAction: isCompany
                    ? NeedsActionOf(b, members.ContainsKey(b.Id), flagged.Contains(b.Id), now)
                    : null))
            .ToList();
    }

    /// <summary>
    /// Commission and the estimated net amount are for the worker or company admin, never for members.
    /// </summary>
    private static ProviderPrice PriceFor(Booking booking, BookingCaller caller)
    {
        var total = booking.FinalAmount ?? booking.EstimatedTotal;
        if (caller == BookingCaller.CompanyMember)
        {
            return new ProviderPrice(booking.EstimatedTotal, total, booking.VisitFee, null, null);
        }

        decimal? net = total is { } amount ? Math.Round(amount * (100 - booking.CommissionPercent) / 100, 2) : null;
        return new ProviderPrice(booking.EstimatedTotal, total, booking.VisitFee, booking.CommissionPercent, net);
    }

    private static bool IsAssignmentOverdue(Booking booking, bool hasMember, DateTime nowUtc) =>
        AllowedActions.NeedsMember(booking) && !hasMember && booking.AssignDueAt is { } due && nowUtc > due;

    private static string? NeedsActionOf(Booking booking, bool hasMember, bool extraWorkFlagged, DateTime nowUtc) =>
        extraWorkFlagged ? "extra-work-flagged"
        : !AllowedActions.NeedsMember(booking) || hasMember ? null
        : IsAssignmentOverdue(booking, hasMember, nowUtc) ? "assignment-overdue"
        : "assign-member";

    private BookingCaller CallerOf(CompanyMember? membership) => BookingCallers.Of(membership, currentUser);
}
