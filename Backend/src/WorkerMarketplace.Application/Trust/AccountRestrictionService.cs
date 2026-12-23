using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Identity;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Application.Trust.Contracts;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Application.Trust;

/// <summary>
/// Restricting, suspending and reactivating accounts, and suspending whole providers (§7, FR-AUTH-012, FR-TRS-002,
/// FR-TRS-007/008, UX-23/24). <c>Users.Status</c> holds the current value and <c>trs.AccountRestrictions</c> the
/// history. Active bookings carry on unless the admin cancels them; a safety suspension must cancel them, with no
/// fee for anyone. Admins never act on their own account.
/// </summary>
public sealed class AccountRestrictionService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IClock clock,
    IBookingCalendar calendar,
    IUserAccessNotifier accessNotifier,
    AuditTrail audit,
    BookingCancellationService cancellations)
{
    private const string Actor = ActorRoles.Admin;

    // ---------- users ----------

    public async Task<UserRestricted> RestrictAsync(Guid id, string? ifMatch, RestrictUserRequest input,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var callerId = currentUser.RequireUserId();
        var target = await FindUserAsync(id, ct).ConfigureAwait(false);
        await AdminPeople.EnsureNotSelfAsync(db, callerId, target, ct).ConfigureAwait(false);
        var reason = await AdminPeople.ReasonAsync(db, ReasonLists.RestrictionReason, input.Reason?.Code, ct)
            .ConfigureAwait(false);
        var note = input.Reason!.Text!.Trim();
        AccountRestriction? row = null;
        User? user = null;
        await InTransactionAsync(async (now, token) =>
        {
            user = await LockUserAsync(target.Id, ifMatch, token).ConfigureAwait(false);
            if (user.Status != UserStatus.Active)
            {
                throw AdminPeople.StateConflict(user.Status == UserStatus.Restricted
                    ? "This account is already restricted."
                    : $"A {user.Status.ToString().ToLowerInvariant()} account can't be restricted.");
            }

            row = Start(user, RestrictionLevel.Restricted, reason, note, input.EndsAtUtc, callerId, now);
            user.Status = UserStatus.Restricted;
            audit.Add("user.restrict", nameof(User), user.PublicId.ToString(), callerId, currentUser.StaffRole(),
                after: new { status = "Restricted", reasonCode = reason.Code, endsAtUtc = input.EndsAtUtc, tellUser = input.TellUser != false },
                note: note);
            if (input.TellUser != false)
            {
                await AdminPeople.NotifyAsync(db, user.Id, "account.restricted", "Your account is restricted",
                    $"You can't start new bookings or jobs for now. Reason: {reason.LabelEn}. Your current bookings carry on; contact support if you have questions.",
                    "तपाईंको खाता सीमित गरिएको छ",
                    $"अहिलेलाई नयाँ बुकिङ वा काम सुरु गर्न मिल्दैन। कारण: {reason.LabelNe ?? reason.LabelEn}। चलिरहेका बुकिङ जारी रहन्छन्; प्रश्न भए सहायतामा सम्पर्क गर्नुहोस्।",
                    token).ConfigureAwait(false);
            }
        }, ct).ConfigureAwait(false);
        accessNotifier.Changed(target.PublicId);
        return new UserRestricted(target.PublicId, "Restricted", row!.PublicId) { Etag = Concurrency.ETag(user!.RowVersion) };
    }

    /// <summary>Suspends an account; <c>mayCancel</c> says the caller holds <c>bookings.cancel</c>.</summary>
    public async Task<Suspended> SuspendAsync(Guid id, string? ifMatch, SuspendRequest input, bool mayCancel,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var callerId = currentUser.RequireUserId();
        var target = await FindUserAsync(id, ct).ConfigureAwait(false);
        await AdminPeople.EnsureNotSelfAsync(db, callerId, target, ct).ConfigureAwait(false);
        var reason = await AdminPeople.ReasonAsync(db, ReasonLists.RestrictionReason, input.Reason?.Code, ct)
            .ConfigureAwait(false);
        var cancel = CheckCancel(reason, input.CancelActiveBookings == true, mayCancel);
        var note = input.Reason!.Text!.Trim();
        var cancelled = new List<CancelledBookingRef>();
        var continuing = 0;
        User? user = null;
        await InTransactionAsync(async (now, token) =>
        {
            cancelled.Clear();
            user = await LockUserAsync(target.Id, ifMatch, token).ConfigureAwait(false);
            if (user.Status is not (UserStatus.Active or UserStatus.Restricted))
            {
                throw AdminPeople.StateConflict(user.Status == UserStatus.Suspended
                    ? "This account is already suspended."
                    : $"A {user.Status.ToString().ToLowerInvariant()} account can't be suspended.");
            }

            await LiftCurrentAsync(user.Id, callerId, now, token).ConfigureAwait(false);
            Start(user, RestrictionLevel.Suspended, reason, note, null, callerId, now);
            user.Status = UserStatus.Suspended;
            var sessionsEnded = await StaffSessions.EndAllAsync(db, user.Id, now, "Suspended", token).ConfigureAwait(false);

            var bookings = await ActiveBookingsOfUserAsync(user.Id, token).ConfigureAwait(false);
            continuing = await CancelOrCountAsync(bookings, cancel, user.Id, note, callerId, now, cancelled, token)
                .ConfigureAwait(false);
            audit.Add("user.suspend", nameof(User), user.PublicId.ToString(), callerId, currentUser.StaffRole(),
                after: new
                {
                    status = "Suspended", reasonCode = reason.Code, sessionsEnded, tellUser = input.TellUser != false,
                    cancelledBookings = cancelled.Select(c => c.BookingNumber).ToList(), continuingBookings = continuing,
                },
                note: note);
            if (input.TellUser != false)
            {
                await AdminPeople.NotifyAsync(db, user.Id, "account.suspended", "Your account is suspended",
                    $"Reason: {reason.LabelEn}. You can still pay what you owe and contact support.",
                    "तपाईंको खाता निलम्बन गरिएको छ",
                    $"कारण: {reason.LabelNe ?? reason.LabelEn}। तपाईं बाँकी रकम तिर्न र सहायतामा सम्पर्क गर्न सक्नुहुन्छ।",
                    token).ConfigureAwait(false);
            }
        }, ct).ConfigureAwait(false);
        accessNotifier.Changed(target.PublicId);
        return new Suspended("Suspended", cancelled, continuing) { Etag = Concurrency.ETag(user!.RowVersion) };
    }

    public async Task<Reactivated> ReactivateUserAsync(Guid id, string? ifMatch, LiftRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var callerId = currentUser.RequireUserId();
        var target = await FindUserAsync(id, ct).ConfigureAwait(false);
        await AdminPeople.EnsureNotSelfAsync(db, callerId, target, ct).ConfigureAwait(false);
        var note = input.Reason!.Text!.Trim();
        User? user = null;
        await InTransactionAsync(async (now, token) =>
        {
            user = await LockUserAsync(target.Id, ifMatch, token).ConfigureAwait(false);
            if (user.Status is not (UserStatus.Restricted or UserStatus.Suspended))
            {
                throw AdminPeople.StateConflict("Only a restricted or suspended account can be reactivated.");
            }

            var from = user.Status;
            await LiftCurrentAsync(user.Id, callerId, now, token).ConfigureAwait(false);
            user.Status = UserStatus.Active;
            audit.Add("user.reactivate", nameof(User), user.PublicId.ToString(), callerId, currentUser.StaffRole(),
                before: new { status = from.ToString() }, after: new { status = "Active" }, note: note);
            await AdminPeople.NotifyAsync(db, user.Id, "account.reactivated", "Your account is active again",
                "You can use the app as usual again.", "तपाईंको खाता फेरि सक्रिय छ",
                "तपाईं फेरि सामान्य रूपमा एप प्रयोग गर्न सक्नुहुन्छ।", token).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
        accessNotifier.Changed(target.PublicId);
        return new Reactivated("Active") { Etag = Concurrency.ETag(user!.RowVersion) };
    }

    // ---------- providers ----------

    /// <summary>
    /// The provider (individual or whole company) leaves search and takes no new jobs; the people keep their
    /// accounts and finish existing jobs unless the admin cancels them (FR-ADM-014, FR-TRS-008).
    /// </summary>
    public async Task<Suspended> SuspendProviderAsync(Guid id, string? ifMatch, ProviderSuspendRequest input,
        bool mayCancel, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var callerId = currentUser.RequireUserId();
        var found = await FindProviderAsync(id, ct).ConfigureAwait(false);
        var reason = await AdminPeople.ReasonAsync(db, ReasonLists.RestrictionReason, input.Reason?.Code, ct)
            .ConfigureAwait(false);
        var cancel = CheckCancel(reason, input.CancelActiveBookings == true, mayCancel);
        var note = input.Reason!.Text!.Trim();
        var cancelled = new List<CancelledBookingRef>();
        var continuing = 0;
        Provider? provider = null;
        await InTransactionAsync(async (now, token) =>
        {
            cancelled.Clear();
            await calendar.LockProviderAsync(found.Id, token).ConfigureAwait(false);
            provider = await LockProviderAsync(found.Id, ifMatch, token).ConfigureAwait(false);
            if (provider.Status != ProviderStatus.Approved)
            {
                throw AdminPeople.StateConflict(provider.Status == ProviderStatus.Suspended
                    ? "This provider is already suspended."
                    : "Only an approved provider can be suspended.");
            }

            provider.Status = ProviderStatus.Suspended;
            var bookings = await db.Set<Booking>().AsNoTracking()
                .Where(b => b.ProviderId == provider.Id && BookingStatuses.Active.Contains(b.Status))
                .Select(b => new BookingKey(b.Id, b.ProviderId, b.CustomerUserId)).ToListAsync(token).ConfigureAwait(false);
            continuing = await CancelOrCountAsync(bookings, cancel, null, note, callerId, now, cancelled, token)
                .ConfigureAwait(false);
            audit.Add("provider.suspend", nameof(Provider), provider.PublicId.ToString(), callerId, currentUser.StaffRole(),
                after: new
                {
                    status = "Suspended", reasonCode = reason.Code,
                    cancelledBookings = cancelled.Select(c => c.BookingNumber).ToList(), continuingBookings = continuing,
                },
                note: note);
            await AdminPeople.NotifyAsync(db, provider.OwnerUserId, "provider.suspended", "Your provider account is suspended",
                $"You won't get new jobs for now. Reason: {reason.LabelEn}. Please finish your current jobs; contact support if you have questions.",
                "तपाईंको सेवा प्रदायक खाता निलम्बन गरिएको छ",
                $"अहिलेलाई नयाँ काम आउँदैन। कारण: {reason.LabelNe ?? reason.LabelEn}। चलिरहेका काम पूरा गर्नुहोस्; प्रश्न भए सहायतामा सम्पर्क गर्नुहोस्।",
                token).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
        return new Suspended("Suspended", cancelled, continuing) { Etag = Concurrency.ETag(provider!.RowVersion) };
    }

    public async Task<Reactivated> ReactivateProviderAsync(Guid id, string? ifMatch, LiftRequest input,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var callerId = currentUser.RequireUserId();
        var found = await FindProviderAsync(id, ct).ConfigureAwait(false);
        var note = input.Reason!.Text!.Trim();
        Provider? provider = null;
        await InTransactionAsync(async (now, token) =>
        {
            provider = await LockProviderAsync(found.Id, ifMatch, token).ConfigureAwait(false);
            if (provider.Status != ProviderStatus.Suspended)
            {
                throw AdminPeople.StateConflict("Only a suspended provider can be reactivated.");
            }

            provider.Status = ProviderStatus.Approved;
            audit.Add("provider.reactivate", nameof(Provider), provider.PublicId.ToString(), callerId,
                currentUser.StaffRole(), before: new { status = "Suspended" }, after: new { status = "Approved" },
                note: note);
            await AdminPeople.NotifyAsync(db, provider.OwnerUserId, "provider.reactivated",
                "Your provider account is active again", "You can get new jobs again.",
                "तपाईंको सेवा प्रदायक खाता फेरि सक्रिय छ", "तपाईंले फेरि नयाँ काम पाउन सक्नुहुन्छ।", token)
                .ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
        return new Reactivated("Approved") { Etag = Concurrency.ETag(provider!.RowVersion) };
    }

    // ---------- shared steps ----------

    private sealed record BookingKey(long Id, long ProviderId, long CustomerUserId);

    /// <summary>A safety reason needs the cancel; cancelling needs <c>bookings.cancel</c>.</summary>
    private static bool CheckCancel(ReasonCode reason, bool cancel, bool mayCancel)
    {
        if (reason.Code == AdminPeople.SafetyConcern && !cancel)
        {
            throw AdminPeople.SafetyCancelNeeded();
        }

        if (cancel && !mayCancel)
        {
            throw AdminPeople.CancelNotAllowed();
        }

        return cancel;
    }

    /// <summary>
    /// Bookings the person is part of: as customer, as the owner of a provider, or as the member doing the job.
    /// </summary>
    private async Task<List<BookingKey>> ActiveBookingsOfUserAsync(long userId, CancellationToken ct)
    {
        var owned = db.Set<Provider>().Where(p => p.OwnerUserId == userId).Select(p => p.Id);
        var assigned = db.Set<BookingAssignment>().Where(a => a.IsActive && a.MemberUserId == userId).Select(a => a.BookingId);
        return await db.Set<Booking>().AsNoTracking()
            .Where(b => BookingStatuses.Active.Contains(b.Status)
                        && (b.CustomerUserId == userId || owned.Contains(b.ProviderId) || assigned.Contains(b.Id)))
            .Select(b => new BookingKey(b.Id, b.ProviderId, b.CustomerUserId))
            .ToListAsync(ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Cancels the bookings that can still be cancelled (before work starts) when asked; the rest carry on.
    /// Providers are locked in id order so two suspensions can't wait on each other. Returns how many carry on.
    /// <c>suspendedUserId</c> (the suspended person; null for a provider) picks the reason that names their side.
    /// </summary>
    private async Task<int> CancelOrCountAsync(List<BookingKey> bookings, bool cancel, long? suspendedUserId,
        string note, long callerId, DateTime now, List<CancelledBookingRef> cancelled, CancellationToken ct)
    {
        if (!cancel)
        {
            return bookings.Count;
        }

        var providerSide = await AdminPeople.ReasonAsync(db, ReasonLists.AdminCancel, "provider-suspended-safety", ct)
            .ConfigureAwait(false);
        var customerSide = await AdminPeople.ReasonAsync(db, ReasonLists.AdminCancel, "customer-suspended-safety", ct)
            .ConfigureAwait(false);
        foreach (var providerId in bookings.Select(b => b.ProviderId).Distinct().Order())
        {
            await calendar.LockProviderAsync(providerId, ct).ConfigureAwait(false);
        }

        var continuing = 0;
        foreach (var key in bookings.OrderBy(b => b.Id))
        {
            var booking = await db.Set<Booking>().FirstAsync(b => b.Id == key.Id, ct).ConfigureAwait(false);
            await db.Entry(booking).ReloadAsync(ct).ConfigureAwait(false);
            if (!BookingStatuses.Cancellable.Contains(booking.Status))
            {
                continuing++;
                continue;
            }

            var reason = suspendedUserId == booking.CustomerUserId ? customerSide : providerSide;
            await cancellations.CancelByStaffAsync(booking, reason.Id, note, customerCaused: false, callerId, Actor, now, ct)
                .ConfigureAwait(false);
            audit.Add("booking.cancel", nameof(Booking), booking.PublicId.ToString(), callerId, currentUser.StaffRole(),
                after: new { status = "Cancelled", reasonCode = reason.Code, customerCaused = false, fee = 0 },
                note: note);
            cancelled.Add(new CancelledBookingRef(booking.BookingNumber, booking.Status.ToString()));
        }

        return continuing;
    }

    private AccountRestriction Start(User user, RestrictionLevel level, ReasonCode reason, string note, DateTime? endsAt,
        long callerId, DateTime now)
    {
        var row = new AccountRestriction
        {
            UserId = user.Id,
            Level = level,
            ReasonCodeId = reason.Id,
            Note = note,
            StartsAt = now,
            EndsAt = endsAt,
            CreatedByUserId = callerId,
        };
        db.Set<AccountRestriction>().Add(row);
        return row;
    }

    private async Task LiftCurrentAsync(long userId, long callerId, DateTime now, CancellationToken ct)
    {
        var current = await db.Set<AccountRestriction>().Where(r => r.UserId == userId && r.LiftedAt == null)
            .ToListAsync(ct).ConfigureAwait(false);
        foreach (var row in current)
        {
            row.LiftedAt = now;
            row.LiftedByUserId = callerId;
        }

        if (current.Count > 0)
        {
            // The filtered unique index allows one restriction in force: lift before the new one is added.
            await db.SaveChangesOrFailIfChangedAsync(ct).ConfigureAwait(false);
        }
    }

    private async Task<User> FindUserAsync(Guid id, CancellationToken ct) =>
        await db.Set<User>().AsNoTracking().FirstOrDefaultAsync(u => u.PublicId == id && !u.IsStaff, ct)
            .ConfigureAwait(false)
        ?? throw AppException.NotFound();

    private async Task<Provider> FindProviderAsync(Guid id, CancellationToken ct) =>
        await db.Set<Provider>().AsNoTracking().FirstOrDefaultAsync(p => p.PublicId == id, ct).ConfigureAwait(false)
        ?? throw AppException.NotFound();

    private async Task<User> LockUserAsync(long userId, string? ifMatch, CancellationToken ct)
    {
        var user = await db.Set<User>().FirstAsync(u => u.Id == userId, ct).ConfigureAwait(false);
        await db.Entry(user).ReloadAsync(ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, Concurrency.ETag(user.RowVersion));
        return user;
    }

    private async Task<Provider> LockProviderAsync(long providerId, string? ifMatch, CancellationToken ct)
    {
        var provider = await db.Set<Provider>().FirstAsync(p => p.Id == providerId, ct).ConfigureAwait(false);
        await db.Entry(provider).ReloadAsync(ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, Concurrency.ETag(provider.RowVersion));
        return provider;
    }

    private async Task InTransactionAsync(Func<DateTime, CancellationToken, Task> work, CancellationToken ct)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async token =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(token).ConfigureAwait(false);
            await work(clock.UtcNow.UtcDateTime, token).ConfigureAwait(false);
            await db.SaveChangesOrFailIfChangedAsync(token).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(token).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
    }
}
