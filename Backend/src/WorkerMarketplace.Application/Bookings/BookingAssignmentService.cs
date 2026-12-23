using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Bookings.Contracts;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Companies;
using WorkerMarketplace.Application.Discovery;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Bookings;

/// <summary>
/// A company admin choosing which team member does an accepted job, and moving it to another member before they set
/// off. Runs under the company's lock, so two admins can't hand one member two jobs at the same time.
/// </summary>
public sealed class BookingAssignmentService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    IBookingCalendar calendar,
    CurrentCompanyLookup companies,
    EligibleProviderFinder finder,
    BookingHistory history,
    BookingLookups lookups)
{
    /// <summary>
    /// POST /bookings/{id}/assign. A fixed-price job moves from Assigned (waiting for a member) to Accepted. Allowed
    /// until the start time, also after the "assign by" time (the answer then says the assignment was overdue).
    /// </summary>
    public async Task<BookingSummary> AssignAsync(Guid bookingId, AssignRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var company = await companies.FindMyCompanyAsync(ct).ConfigureAwait(false);
        await EnsureOurBookingAsync(bookingId, company, ct).ConfigureAwait(false);
        var member = await MemberOfAsync(company, input.MemberUserId!.Value, ct).ConfigureAwait(false);

        return await ChangeAsync(bookingId, company, async (booking, current, now) =>
        {
            if (current is not null)
            {
                throw BookingErrors.HasMemberAlready();
            }

            if (!AllowedActions.NeedsMember(booking) || now >= booking.SlotStart)
            {
                throw BookingErrors.InvalidState(booking.Status,
                    AllowedActions.For(booking, BookingCaller.CompanyAdmin, now));
            }

            await EnsureMemberCanTakeAsync(member, company, booking, ct).ConfigureAwait(false);
            AddAssignment(booking, company, member.UserId, now);

            // A fixed-price job moves on to Accepted; accepted inspection and quoted jobs keep their status.
            var fromStatus = booking.Status;
            if (booking.Status == BookingStatus.Assigned)
            {
                booking.Status = BookingStatus.Accepted;
            }

            history.Record(booking, fromStatus, BookingActions.Assign, currentUser.RequireUserId(),
                ActorRoles.CompanyAdmin, now, repeatKey: RepeatKey(), memberUserId: member.UserId);
        }, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// POST /bookings/{id}/reassign: the job moves to another member before the first one has set off. The status
    /// stays the same; the old assignment is kept, marked as reassigned.
    /// </summary>
    public async Task<BookingSummary> ReassignAsync(Guid bookingId, ReassignRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var company = await companies.FindMyCompanyAsync(ct).ConfigureAwait(false);
        await EnsureOurBookingAsync(bookingId, company, ct).ConfigureAwait(false);
        var member = await MemberOfAsync(company, input.MemberUserId!.Value, ct).ConfigureAwait(false);
        var note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim();

        return await ChangeAsync(bookingId, company, async (booking, current, now) =>
        {
            if (current is null || booking.Status is not (BookingStatus.Accepted or BookingStatus.QuotationApproved)
                || booking.EnRouteAt is not null)
            {
                var message = booking.EnRouteAt is null
                    ? "This booking has changed. Please refresh."
                    : "Travel has already started.";
                throw BookingErrors.InvalidState(booking.Status,
                    AllowedActions.For(booking, BookingCaller.CompanyAdmin, now, current is not null), message);
            }

            if (current.MemberUserId == member.UserId)
            {
                throw FieldErrors.Invalid("memberUserId", "SAME_MEMBER", "This member already has the job.");
            }

            await EnsureMemberCanTakeAsync(member, company, booking, ct).ConfigureAwait(false);
            current.IsActive = false;
            current.EndedAt = now;
            current.EndReason = AssignmentEndReason.Reassigned;

            // Save the ended row first: the database allows only one current assignment per booking.
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            AddAssignment(booking, company, member.UserId, now);
            // Each assignment is its own event: a job can be moved more than once.
            history.Record(booking, booking.Status, BookingActions.Reassign, currentUser.RequireUserId(),
                ActorRoles.CompanyAdmin, now, note: note, repeatKey: RepeatKey(), memberUserId: member.UserId,
                previousMemberUserId: current.MemberUserId);
        }, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// The steps shared by assign and reassign: lock the company, read the booking and its current assignment again,
    /// apply the change and save.
    /// </summary>
    private async Task<BookingSummary> ChangeAsync(Guid bookingId, Provider company,
        Func<Booking, BookingAssignment?, DateTime, Task> change, CancellationToken ct)
    {
        Booking? booking = null;
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async attemptToken =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(attemptToken).ConfigureAwait(false);
            await calendar.LockProviderAsync(company.Id, attemptToken).ConfigureAwait(false);
            booking = await db.Set<Booking>().FirstAsync(b => b.PublicId == bookingId, attemptToken)
                .ConfigureAwait(false);
            await db.Entry(booking).ReloadAsync(attemptToken).ConfigureAwait(false);
            var current = await db.Set<BookingAssignment>()
                .FirstOrDefaultAsync(a => a.BookingId == booking.Id && a.IsActive, attemptToken)
                .ConfigureAwait(false);

            await change(booking, current, clock.UtcNow.UtcDateTime).ConfigureAwait(false);
            await db.SaveChangesOrFailIfChangedAsync(attemptToken).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(attemptToken).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);

        var now = clock.UtcNow.UtcDateTime;
        var member = await lookups.MemberOfBookingAsync(booking!.Id, ct).ConfigureAwait(false);
        return new BookingSummary(booking.PublicId, booking.BookingNumber, booking.BookingType, booking.Status,
            AllowedActions.For(booking, BookingCaller.CompanyAdmin, now, hasMember: member is not null),
            AssignDueAtUtc: booking.AssignDueAt, Member: member,
            AssignmentOverdue: booking.AssignDueAt is { } due && now > due);
    }

    /// <summary>The booking belongs to the caller's company; asking for another company's is logged.</summary>
    private async Task EnsureOurBookingAsync(Guid bookingId, Provider company, CancellationToken ct)
    {
        var ours = await db.Set<Booking>().AnyAsync(b => b.PublicId == bookingId && b.ProviderId == company.Id, ct)
            .ConfigureAwait(false);
        if (!ours)
        {
            throw await companies.DenyOtherCompanyAsync("Booking", bookingId, ct).ConfigureAwait(false);
        }
    }

    /// <summary>A member of this company (any status); someone outside it is "not found".</summary>
    private async Task<CompanyMember> MemberOfAsync(Provider company, Guid memberUserId, CancellationToken ct) =>
        await (from member in db.Set<CompanyMember>().AsNoTracking()
               join user in db.Set<User>().AsNoTracking() on member.UserId equals user.Id
               where user.PublicId == memberUserId && member.CompanyProviderId == company.Id
               orderby member.Status == MemberStatus.Active descending, member.Id descending
               select member)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false)
        ?? throw AppException.NotFound();

    /// <summary>
    /// The member can do this job: still in the team with an active account, ID checked, on duty, working at that
    /// time and not busy with another job then.
    /// </summary>
    private async Task EnsureMemberCanTakeAsync(CompanyMember member, Provider company, Booking booking,
        CancellationToken ct)
    {
        var accountActive = await db.Set<User>()
            .AnyAsync(u => u.Id == member.UserId && u.Status == UserStatus.Active, ct).ConfigureAwait(false);
        if (member.Status != MemberStatus.Active || !accountActive)
        {
            throw BookingErrors.MemberCannotTakeIt("DEACTIVATED");
        }

        var idChecked = await db.Set<WorkerProfile>()
            .AnyAsync(w => w.UserId == member.UserId && w.IdVerifiedAt != null && !w.IdChangePendingReview, ct)
            .ConfigureAwait(false);
        if (!idChecked || !member.CanBeAssigned)
        {
            throw BookingErrors.MemberCannotTakeIt("ID_NOT_APPROVED");
        }

        if (!member.IsOnDuty)
        {
            throw BookingErrors.MemberCannotTakeIt("OFF_DUTY");
        }

        var slot = new TimeSlot(booking.SlotStart, booking.SlotEnd);
        var companyCalendar = await finder.CalendarOfAsync(company, SlotGrid.NepalDateOf(slot.StartUtc), ct)
            .ConfigureAwait(false);
        var problem = companyCalendar.MemberProblemAt(member.UserId, slot, booking.Id);
        if (problem == "SLOT_TAKEN")
        {
            throw BookingErrors.Taken();
        }

        if (problem is not null)
        {
            throw BookingErrors.MemberCannotTakeIt(problem);
        }
    }

    private void AddAssignment(Booking booking, Provider company, long memberUserId, DateTime now) =>
        db.Set<BookingAssignment>().Add(new BookingAssignment
        {
            BookingId = booking.Id, ProviderId = company.Id, ProviderType = ProviderType.Company,
            MemberUserId = memberUserId, SlotStart = booking.SlotStart, SlotEnd = booking.SlotEnd,
            AssignedByUserId = currentUser.RequireUserId(), AssignedAt = now,
        });

    /// <summary>Makes each assignment its own event, even two in the same instant.</summary>
    private static string RepeatKey() => Guid.CreateVersion7().ToString("N");
}
