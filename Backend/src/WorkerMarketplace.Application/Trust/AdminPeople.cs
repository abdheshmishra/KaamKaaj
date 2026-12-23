using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Communication;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Operations;

namespace WorkerMarketplace.Application.Trust;

/// <summary>Rules shared by the admin user, provider and booking pages (§7, §8).</summary>
internal static class AdminPeople
{
    public const string SelfActionNotAllowed = "SELF_ACTION_NOT_ALLOWED";
    public const string InvalidStateTransition = "INVALID_STATE_TRANSITION";
    public const string SafetyCancelRequired = "SAFETY_CANCEL_REQUIRED";

    /// <summary>The restriction reason that makes cancelling the person's bookings compulsory (UX-23).</summary>
    public const string SafetyConcern = "safety-concern";

    public static readonly RoleId[] ProviderRoles = [RoleId.IndividualWorker, RoleId.CompanyAdmin, RoleId.CompanyMember];

    /// <summary>What a restriction stops the person doing (FR-AUTH-012, UX-24).</summary>
    public static IReadOnlyList<string> BlocksOf(UserStatus status) => status switch
    {
        UserStatus.Restricted => ["createBooking", "acceptJobs", "sendQuotes"],
        UserStatus.Suspended => ["useApp"],
        _ => [],
    };

    public static AppException StateConflict(string message) =>
        new(ErrorKind.Conflict, InvalidStateTransition, message);

    public static AppException SelfAction() =>
        new(ErrorKind.BusinessRule, SelfActionNotAllowed, "You can't do this to your own account.");

    public static AppException SafetyCancelNeeded() =>
        new AppException(ErrorKind.BusinessRule, SafetyCancelRequired,
                "A safety suspension must cancel the account's active bookings.")
            .WithDetail("field", "cancelActiveBookings");

    public static AppException CancelNotAllowed() =>
        new(ErrorKind.Forbidden, ErrorCodes.Forbidden, "Cancelling bookings needs the bookings.cancel permission.");

    /// <summary>A reason from one of the admin lists; the words are checked by the validator.</summary>
    public static async Task<ReasonCode> ReasonAsync(IAppDbContext db, string list, string? code, CancellationToken ct) =>
        await db.Set<ReasonCode>().AsNoTracking()
            .FirstOrDefaultAsync(r => r.ListCode == list && r.Code == code && r.IsActive, ct).ConfigureAwait(false)
        ?? throw FieldErrors.Invalid("reason.code", "INVALID_VALUE", "Please choose a reason from the list.");

    /// <summary>
    /// The caller's own account, or their customer account with the same phone (a staff member may have one, T-18):
    /// staff never act on themselves.
    /// </summary>
    public static async Task EnsureNotSelfAsync(IAppDbContext db, long callerId, User target, CancellationToken ct)
    {
        if (target.Id == callerId)
        {
            throw SelfAction();
        }

        var callerPhone = await db.Set<User>().AsNoTracking().Where(u => u.Id == callerId)
            .Select(u => u.PhoneNumber).FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (callerPhone is not null && callerPhone == target.PhoneNumber)
        {
            throw SelfAction();
        }
    }

    /// <summary>
    /// A notice in the person's own notification list. Account notices are written directly: they are about the
    /// person, not a booking, so the booking notification rules don't apply.
    /// </summary>
    public static async Task NotifyAsync(IAppDbContext db, long userId, string type, string titleEn, string bodyEn,
        string titleNe, string bodyNe, CancellationToken ct)
    {
        var person = await db.Set<User>().AsNoTracking().Where(u => u.Id == userId)
            .Select(u => new { u.PreferredLanguage }).FirstAsync(ct).ConfigureAwait(false);
        var hasCustomerRole = await db.Set<UserRole>().AsNoTracking()
            .AnyAsync(r => r.UserId == userId && r.RoleId == RoleId.Customer && r.RevokedAt == null, ct)
            .ConfigureAwait(false);
        var nepali = person.PreferredLanguage == "ne";
        db.Set<Notification>().Add(new Notification
        {
            UserId = userId,
            Side = hasCustomerRole ? NotificationSide.Customer : NotificationSide.Provider,
            Type = type,
            Title = nepali ? titleNe : titleEn,
            Body = nepali ? bodyNe : bodyEn,
        });
    }

    public static string? FirstPart(string? name) =>
        string.IsNullOrWhiteSpace(name) ? null : name.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];
}
