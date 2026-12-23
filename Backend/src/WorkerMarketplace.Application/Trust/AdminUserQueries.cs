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
using WorkerMarketplace.Core.Payments;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Application.Trust;

/// <summary>
/// Users as admins see them (§7): search, detail and showing a phone number once. Staff accounts are not listed
/// here (they are managed on the staff page). Searched words are never logged.
/// </summary>
public sealed class AdminUserQueries(IAppDbContext db, ICurrentUser currentUser, AuditTrail audit)
{
    private const int MaxCases = 20;

    public async Task<AdminUserList> SearchAsync(UserSearchRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var users = db.Set<User>().AsNoTracking().Where(u => !u.IsStaff);
        var filters = request.Filters;
        if (!string.IsNullOrWhiteSpace(request.Q))
        {
            users = Matching(users, request.Q.Trim());
        }

        if (filters?.Status is { Count: > 0 } statuses)
        {
            var wanted = statuses.Select(Enum.Parse<UserStatus>).ToList();
            users = users.Where(u => wanted.Contains(u.Status));
        }

        if (filters?.Role is { Count: > 0 } roleNames)
        {
            var roles = roleNames.Select(Enum.Parse<RoleId>).ToList();
            users = users.Where(u => db.Set<UserRole>().Any(r => r.UserId == u.Id && r.RevokedAt == null
                                                                 && roles.Contains(r.RoleId)));
        }

        if (filters?.KycStatus is { } kyc)
        {
            var status = Enum.Parse<ApplicationStatus>(kyc);
            users = users.Where(u => db.Set<ProviderApplication>()
                .Where(a => a.ApplicantUserId == u.Id).OrderByDescending(a => a.Id)
                .Select(a => (ApplicationStatus?)a.Status).FirstOrDefault() == status);
        }

        if (filters?.HasOpenFraudFlag is { } hasFlag)
        {
            users = users.Where(u => db.Set<FraudFlag>().Any(f => f.SubjectUserId == u.Id
                                                                  && f.Status == FraudFlagStatus.Open) == hasFlag);
        }

        if (filters?.JoinedFrom is { } from)
        {
            var start = NepalCalendar.StartOfDayUtc(from);
            users = users.Where(u => u.CreatedAt >= start);
        }

        if (filters?.JoinedTo is { } to)
        {
            var end = NepalCalendar.StartOfDayUtc(to.AddDays(1));
            users = users.Where(u => u.CreatedAt < end);
        }

        users = request.Sort switch
        {
            "createdAtUtc:asc" => users.OrderBy(u => u.CreatedAt).ThenBy(u => u.Id),
            "name:asc" => users.OrderBy(u => u.FullName).ThenBy(u => u.Id),
            _ => users.OrderByDescending(u => u.CreatedAt).ThenByDescending(u => u.Id),
        };

        var page = request.Page ?? 1;
        var size = request.PageSize ?? 20;
        var total = await users.CountAsync(ct).ConfigureAwait(false);
        var rows = await users.Skip((page - 1) * size).Take(size)
            .Select(u => new
            {
                u.Id,
                u.PublicId,
                u.FullName,
                u.PhoneNumber,
                u.Status,
                u.CreatedAt,
                Kyc = db.Set<ProviderApplication>().Where(a => a.ApplicantUserId == u.Id && a.Status != ApplicationStatus.Draft)
                    .OrderByDescending(a => a.Id).Select(a => (ApplicationStatus?)a.Status).FirstOrDefault(),
                LastActive = db.Set<UserSession>().Where(s => s.UserId == u.Id).Max(s => (DateTime?)s.LastSeenAt),
            })
            .ToListAsync(ct).ConfigureAwait(false);
        var roleMap = await RolesAsync(rows.Select(r => r.Id).ToList(), ct).ConfigureAwait(false);
        var items = rows.Select(r => new AdminUserItem(r.PublicId, r.FullName, roleMap.GetValueOrDefault(r.Id, []),
            PhoneMask.Mask(r.PhoneNumber), r.Status.ToString(), r.Kyc?.ToString(), r.CreatedAt, r.LastActive)).ToList();
        return new AdminUserList(items, page, size, total);
    }

    public async Task<AdminUserDetail> DetailAsync(Guid id, IReadOnlySet<string> include, StaffView view,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(include);
        ArgumentNullException.ThrowIfNull(view);
        var user = await FindAsync(id, ct).ConfigureAwait(false);
        var detail = await DetailOfAsync(user, include, view, ct).ConfigureAwait(false);
        await audit.RecordNowAsync("user.view", nameof(User), user.PublicId.ToString(), currentUser.RequireUserId(),
            currentUser.StaffRole(), new { include = include.Order().ToList() }, ct).ConfigureAwait(false);
        return detail;
    }

    /// <summary>The full number, once, with a reason; the audit row never holds the number (NFR-PRV-001).</summary>
    public async Task<RevealedPhone> RevealPhoneAsync(Guid id, RevealPhoneRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var user = await FindAsync(id, ct).ConfigureAwait(false);
        if (user.PhoneNumber is null)
        {
            throw new AppException(ErrorKind.BusinessRule, "NO_PHONE_NUMBER", "This account has no phone number.");
        }

        audit.Add("user.reveal-phone", nameof(User), user.PublicId.ToString(), currentUser.RequireUserId(),
            currentUser.StaffRole(), note: request.Reason!.Text!.Trim());
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return new RevealedPhone(user.PhoneNumber);
    }

    internal async Task<User> FindAsync(Guid id, CancellationToken ct) =>
        await db.Set<User>().AsNoTracking().FirstOrDefaultAsync(u => u.PublicId == id && !u.IsStaff, ct)
            .ConfigureAwait(false)
        ?? throw AppException.NotFound();

    /// <summary>A phone number in any format, a public id, part of a name, or the last digits of a phone.</summary>
    private static IQueryable<User> Matching(IQueryable<User> users, string text)
    {
        if (PhoneNumber.TryNormalise(text, out var e164))
        {
            return users.Where(u => u.PhoneNumber == e164);
        }

        if (Guid.TryParse(text, out var publicId))
        {
            return users.Where(u => u.PublicId == publicId);
        }

        var digits = new string(text.Where(char.IsAsciiDigit).ToArray());
        if (digits.Length >= 3 && digits.Length == text.Replace(" ", "", StringComparison.Ordinal).Replace("-", "", StringComparison.Ordinal).Length)
        {
            return users.Where(u => u.PhoneNumber != null && u.PhoneNumber.Contains(digits));
        }

        return users.Where(u => u.FullName != null && u.FullName.Contains(text));
    }

    private async Task<Dictionary<long, IReadOnlyList<string>>> RolesAsync(List<long> userIds, CancellationToken ct)
    {
        var rows = await db.Set<UserRole>().AsNoTracking()
            .Where(r => userIds.Contains(r.UserId) && r.RevokedAt == null)
            .Select(r => new { r.UserId, r.RoleId }).ToListAsync(ct).ConfigureAwait(false);
        return rows.GroupBy(r => r.UserId).ToDictionary(g => g.Key,
            g => (IReadOnlyList<string>)g.OrderBy(r => r.RoleId).Select(r => r.RoleId.ToString()).ToList());
    }

    internal async Task<AdminUserDetail> DetailOfAsync(User user, IReadOnlySet<string> include, StaffView view,
        CancellationToken ct)
    {
        var roles = (await RolesAsync([user.Id], ct).ConfigureAwait(false)).GetValueOrDefault(user.Id, []);
        var lastActive = await db.Set<UserSession>().AsNoTracking().Where(s => s.UserId == user.Id)
            .MaxAsync(s => (DateTime?)s.LastSeenAt, ct).ConfigureAwait(false);
        var history = await (from r in db.Set<AccountRestriction>().AsNoTracking()
                             join reason in db.Set<ReasonCode>().AsNoTracking() on r.ReasonCodeId equals reason.Id
                             join creator in db.Set<User>().AsNoTracking() on r.CreatedByUserId equals creator.Id into creators
                             from creator in creators.DefaultIfEmpty()
                             join lifter in db.Set<User>().AsNoTracking() on r.LiftedByUserId equals lifter.Id into lifters
                             from lifter in lifters.DefaultIfEmpty()
                             where r.UserId == user.Id
                             orderby r.StartsAt descending, r.Id descending
                             select new
                             {
                                 r.PublicId, r.Level, reason.Code, r.Note, By = creator == null ? null : creator.FullName,
                                 r.StartsAt, r.EndsAt, r.LiftedAt, LiftedBy = lifter == null ? null : lifter.FullName,
                             })
            .ToListAsync(ct).ConfigureAwait(false);
        var current = history.FirstOrDefault(h => h.LiftedAt is null);
        var restriction = current is null || user.Status is not (UserStatus.Restricted or UserStatus.Suspended)
            ? null
            : new CurrentRestriction(current.PublicId, current.Level.ToString(), current.Code, current.By,
                current.StartsAt, current.EndsAt, AdminPeople.BlocksOf(user.Status));

        var providers = await ProvidersOfAsync(user.Id, ct).ConfigureAwait(false);
        var asCustomer = await db.Set<Booking>().AsNoTracking().CountAsync(b => b.CustomerUserId == user.Id, ct)
            .ConfigureAwait(false);
        var active = await db.Set<Booking>().AsNoTracking()
            .CountAsync(b => b.CustomerUserId == user.Id && BookingStatuses.Active.Contains(b.Status), ct)
            .ConfigureAwait(false);

        IReadOnlyList<UserCaseItem>? cases = null;
        if (include.Contains("cases"))
        {
            cases = (await db.Set<SupportCase>().AsNoTracking()
                    .Where(c => c.RaisedByUserId == user.Id || c.AgainstUserId == user.Id)
                    .OrderByDescending(c => c.Id).Take(MaxCases)
                    .Select(c => new { c.PublicId, c.CaseNumber, c.Type, c.Status })
                    .ToListAsync(ct).ConfigureAwait(false))
                .Select(c => new UserCaseItem(c.PublicId, c.CaseNumber, c.Type.ToString(), c.Status.ToString()))
                .ToList();
        }

        UserPayments? payments = null;
        if (include.Contains("payments") && view.Payments)
        {
            var unpaid = await (from p in db.Set<Payment>().AsNoTracking()
                                join b in db.Set<Booking>().AsNoTracking() on p.BookingId equals b.Id
                                where b.CustomerUserId == user.Id && p.Purpose == PaymentPurpose.CancellationFee
                                      && p.Status == PaymentStatus.Pending
                                select p.Amount)
                .ToListAsync(ct).ConfigureAwait(false);
            payments = new UserPayments(unpaid.Sum(), unpaid.Count);
        }

        IReadOnlyList<FlagItem>? flags = null;
        if (include.Contains("flags") && view.Fraud)
        {
            flags = (await db.Set<FraudFlag>().AsNoTracking().Where(f => f.SubjectUserId == user.Id)
                    .OrderByDescending(f => f.Id).Take(MaxCases).ToListAsync(ct).ConfigureAwait(false))
                .Select(f => new FlagItem(f.PublicId, f.FlagType, f.Source.ToString(), f.Severity.ToString(),
                    f.Status.ToString(), f.Note, f.CreatedAt))
                .ToList();
        }

        return new AdminUserDetail(user.PublicId, user.FullName, roles, user.Status.ToString(), user.PreferredLanguage,
            PhoneMask.Mask(user.PhoneNumber), user.CreatedAt, lastActive, restriction, providers,
            new UserBookingsSummary(asCustomer, active), cases, payments, flags,
            history.Select(h => new RestrictionHistoryItem(h.PublicId, h.Level.ToString(), h.Code, h.Note, h.By,
                h.StartsAt, h.EndsAt, h.LiftedAt, h.LiftedBy)).ToList(),
            AllowedActions(user, view))
        {
            Etag = Concurrency.ETag(user.RowVersion),
        };
    }

    /// <summary>The provider the person owns, and the companies they work in.</summary>
    private async Task<IReadOnlyList<UserProviderLink>> ProvidersOfAsync(long userId, CancellationToken ct)
    {
        var owned = await db.Set<Provider>().AsNoTracking().Where(p => p.OwnerUserId == userId)
            .Select(p => new { p.PublicId, p.Type, p.DisplayName, p.Status }).ToListAsync(ct).ConfigureAwait(false);
        var memberOf = await (from m in db.Set<CompanyMember>().AsNoTracking()
                              join p in db.Set<Provider>().AsNoTracking() on m.CompanyProviderId equals p.Id
                              where m.UserId == userId && p.OwnerUserId != userId
                              select new { p.PublicId, p.Type, p.DisplayName, p.Status, m.MemberRole })
            .ToListAsync(ct).ConfigureAwait(false);
        return owned.Select(p => new UserProviderLink(p.PublicId, p.Type.ToString(), p.DisplayName, p.Status.ToString(), "Owner"))
            .Concat(memberOf.Select(p => new UserProviderLink(p.PublicId, p.Type.ToString(), p.DisplayName,
                p.Status.ToString(), p.MemberRole.ToString())))
            .ToList();
    }

    private List<string> AllowedActions(User user, StaffView view)
    {
        var actions = new List<string>();
        var self = user.Id == currentUser.UserId;
        if (view.Restrict && !self)
        {
            switch (user.Status)
            {
                case UserStatus.Active:
                    actions.Add("restrict");
                    actions.Add("suspend");
                    break;
                case UserStatus.Restricted:
                    actions.Add("suspend");
                    actions.Add("reactivate");
                    break;
                case UserStatus.Suspended:
                    actions.Add("reactivate");
                    break;
            }
        }

        if (user.PhoneNumber is not null)
        {
            actions.Add("revealPhone");
        }

        if (view.Fraud)
        {
            actions.Add("addFraudFlag");
        }

        return actions;
    }
}
