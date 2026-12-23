using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Identity.Contracts;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Application.Identity;

/// <summary>
/// Staff accounts and their permissions, for admins with <c>staff.manage</c> (§15, step 10.1, D-114). Safeguards
/// (UX-32, FR-AUTH-014): nobody changes, deactivates or resets their own account, and the last active holder of
/// <c>staff.manage</c> can't lose it. Every change is audited with the reason. Passwords and link tokens are never
/// shown: links go by email (StaffLinkMailer).
/// </summary>
public sealed class StaffAdminService(
    IAppDbContext db,
    IClock clock,
    ICurrentUser currentUser,
    AuditTrail audit,
    StaffLinkMailer mailer,
    IUserAccessNotifier accessNotifier)
{
    private const string StaffManage = "staff.manage";

    public async Task<PermissionCatalogue> PermissionsAsync(CancellationToken ct)
    {
        var all = await db.Set<Permission>().AsNoTracking().OrderBy(p => p.Id)
            .Select(p => new { p.Code, p.Description }).ToListAsync(ct).ConfigureAwait(false);
        return new PermissionCatalogue(all.Select(p =>
            new PermissionItem(p.Code, p.Description, StaffRoles.GroupOf(p.Code), StaffRoles.RoleOf(p.Code))).ToList());
    }

    public async Task<StaffList> ListAsync(string? role, UserStatus? status, int page, int pageSize, CancellationToken ct)
    {
        var query = StaffUsers();
        if (status is not null)
        {
            query = query.Where(u => u.Status == status);
        }

        if (role is not null)
        {
            var roleId = role == StaffRoles.SupportAgent ? RoleId.SupportAgent : RoleId.Admin;
            query = query.Where(u => db.Set<UserRole>().Any(r => r.UserId == u.Id && r.RoleId == roleId && r.RevokedAt == null));
        }

        var total = await query.CountAsync(ct).ConfigureAwait(false);
        var users = await query.OrderBy(u => u.FullName).ThenBy(u => u.Id).Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(ct).ConfigureAwait(false);
        var ids = users.Select(u => u.Id).ToList();
        var roles = await RolesAsync(ids, ct).ConfigureAwait(false);
        var permissions = await CurrentPermissionsAsync(ids, ct).ConfigureAwait(false);
        var items = users.Select(u => new StaffListItem(u.PublicId, u.FullName, u.Email, roles.GetValueOrDefault(u.Id, StaffRoles.Admin),
            permissions.GetValueOrDefault(u.Id, []), StatusText(u.Status), u.LastLoginAt, u.LockedUntil,
            u.MustChangePassword, u.Id == currentUser.UserId)).ToList();
        return new StaffList(items, page, pageSize, total);
    }

    public async Task<StaffDetail> DetailAsync(Guid id, CancellationToken ct)
    {
        var user = await StaffUsers().AsNoTracking().FirstOrDefaultAsync(u => u.PublicId == id, ct).ConfigureAwait(false)
                   ?? throw AppException.NotFound();
        return await DetailOfAsync(user, ct).ConfigureAwait(false);
    }

    public async Task<StaffCreated> CreateAsync(StaffCreateInput input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        mailer.EnsureCanSend();
        var email = input.Email!.Trim();
        PhoneNumber.TryNormalise(input.PhoneNumber, out var phone);
        var permissions = Distinct(input.Permissions!);
        StaffRoles.Check(input.Role!, permissions, await KnownCodesAsync(ct).ConfigureAwait(false));
        if (await db.Set<User>().AnyAsync(u => u.Email == email, ct).ConfigureAwait(false))
        {
            throw new AppException(ErrorKind.Conflict, StaffErrors.DuplicateEmail, "A staff member with this email already exists.");
        }

        await EnsurePhoneFreeAsync(phone, exceptUserId: null, ct).ConfigureAwait(false);
        var callerId = CallerId();
        var now = clock.UtcNow.UtcDateTime;
        User? user = null;
        DateTime expires = default;
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async token =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(token).ConfigureAwait(false);
            user = new User
            {
                FullName = input.FullName!.Trim(),
                Email = email,
                PhoneNumber = phone,
                IsStaff = true,
                Status = UserStatus.Active,
                MustChangePassword = true,
            };
            db.Set<User>().Add(user);
            await db.SaveChangesAsync(token).ConfigureAwait(false);

            db.Set<UserRole>().Add(new UserRole
            {
                UserId = user.Id,
                RoleId = input.Role == StaffRoles.SupportAgent ? RoleId.SupportAgent : RoleId.Admin,
                GrantedAt = now,
            });
            await GrantAsync(user.Id, permissions, callerId, now, token).ConfigureAwait(false);
            expires = await mailer.IssueAsync(user, StaffPasswordLinkPurpose.SetUp, callerId, now, token).ConfigureAwait(false);
            audit.Add("staff.create", nameof(User), user.PublicId.ToString(), callerId, Actor,
                after: new { role = input.Role, permissions }, note: input.Reason!.Text!.Trim());
            await db.SaveChangesAsync(token).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(token).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
        return new StaffCreated(await DetailAsync(user!.PublicId, ct).ConfigureAwait(false), email, expires);
    }

    public async Task<StaffUpdated> UpdateAsync(Guid id, string? ifMatch, StaffUpdateInput input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var found = await FindAsync(id, ct).ConfigureAwait(false);
        if (found.Id == currentUser.UserId)
        {
            throw new AppException(ErrorKind.BusinessRule, StaffErrors.SelfPermissionChange,
                "You can't change your own account. Ask another admin.");
        }

        PhoneNumber.TryNormalise(input.PhoneNumber, out var phone);
        var wanted = Distinct(input.Permissions!);
        var role = (await RolesAsync([found.Id], ct).ConfigureAwait(false)).GetValueOrDefault(found.Id, StaffRoles.Admin);
        StaffRoles.Check(role, wanted, await KnownCodesAsync(ct).ConfigureAwait(false));
        await EnsurePhoneFreeAsync(phone, found.Id, ct).ConfigureAwait(false);

        var callerId = CallerId();
        var now = clock.UtcNow.UtcDateTime;
        IReadOnlyList<string> added = [];
        IReadOnlyList<string> removed = [];
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async token =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(token).ConfigureAwait(false);
            var user = await db.Set<User>().FirstAsync(u => u.Id == found.Id, token).ConfigureAwait(false);
            await db.Entry(user).ReloadAsync(token).ConfigureAwait(false);
            Concurrency.Require(ifMatch, Concurrency.ETag(user.RowVersion));

            var current = await ActiveGrants(user.Id).ToListAsync(token).ConfigureAwait(false);
            var currentCodes = current.Select(g => g.Code).ToHashSet(StringComparer.Ordinal);
            removed = currentCodes.Where(c => !wanted.Contains(c)).Order(StringComparer.Ordinal).ToList();
            added = wanted.Where(c => !currentCodes.Contains(c)).Order(StringComparer.Ordinal).ToList();
            if (removed.Contains(StaffManage))
            {
                await EnsureAnotherManagerAsync(user.Id, token).ConfigureAwait(false);
            }

            foreach (var grant in current.Where(g => removed.Contains(g.Code)))
            {
                grant.Row.RevokedAt = now;
                grant.Row.RevokedByUserId = callerId;
            }

            await GrantAsync(user.Id, added, callerId, now, token).ConfigureAwait(false);
            var nameChanged = user.FullName != input.FullName!.Trim();
            var phoneChanged = user.PhoneNumber != phone;
            user.FullName = input.FullName.Trim();
            user.PhoneNumber = phone;
            db.Entry(user).State = EntityState.Modified; // new ETag even when only permissions changed
            audit.Add("staff.update", nameof(User), user.PublicId.ToString(), callerId, Actor,
                after: new { added, removed, nameChanged, phoneChanged }, note: input.Reason!.Text!.Trim());
            await db.SaveChangesOrFailIfChangedAsync(token).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(token).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
        accessNotifier.Changed(found.PublicId);
        return new StaffUpdated(await DetailAsync(id, ct).ConfigureAwait(false), added, removed);
    }

    public async Task<StaffDeactivated> DeactivateAsync(Guid id, string? ifMatch, StaffReasonInput input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var found = await FindOtherAsync(id, ct).ConfigureAwait(false);
        var callerId = CallerId();
        var now = clock.UtcNow.UtcDateTime;
        var openCases = 0;
        string etag = "";
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async token =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(token).ConfigureAwait(false);
            var user = await db.Set<User>().FirstAsync(u => u.Id == found.Id, token).ConfigureAwait(false);
            await db.Entry(user).ReloadAsync(token).ConfigureAwait(false);
            Concurrency.Require(ifMatch, Concurrency.ETag(user.RowVersion));
            if (user.Status == UserStatus.Deactivated)
            {
                throw AlreadyInState("This account is already deactivated.");
            }

            if (await (from grant in db.Set<StaffPermission>()
                       join permission in db.Set<Permission>() on grant.PermissionId equals permission.Id
                       where grant.UserId == user.Id && grant.RevokedAt == null && permission.Code == StaffManage
                       select grant.Id).AnyAsync(token).ConfigureAwait(false))
            {
                await EnsureAnotherManagerAsync(user.Id, token).ConfigureAwait(false);
            }

            user.Status = UserStatus.Deactivated;
            var sessionsEnded = await StaffSessions.EndAllAsync(db, user.Id, now, "Deactivated", token).ConfigureAwait(false);
            openCases = await OpenCasesAsync(user.Id, token).ConfigureAwait(false);
            audit.Add("staff.deactivate", nameof(User), user.PublicId.ToString(), callerId, Actor,
                after: new { status = "Deactivated", sessionsEnded, openCases }, note: input.Reason!.Text!.Trim());
            await db.SaveChangesOrFailIfChangedAsync(token).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(token).ConfigureAwait(false);
            etag = Concurrency.ETag(user.RowVersion);
        }, ct).ConfigureAwait(false);
        accessNotifier.Changed(found.PublicId);
        return new StaffDeactivated("Deactivated", openCases, etag);
    }

    public async Task<StaffReactivated> ReactivateAsync(Guid id, string? ifMatch, StaffReasonInput input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        mailer.EnsureCanSend();
        var found = await FindOtherAsync(id, ct).ConfigureAwait(false);
        var callerId = CallerId();
        var now = clock.UtcNow.UtcDateTime;
        DateTime expires = default;
        string etag = "";
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async token =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(token).ConfigureAwait(false);
            var user = await db.Set<User>().FirstAsync(u => u.Id == found.Id, token).ConfigureAwait(false);
            await db.Entry(user).ReloadAsync(token).ConfigureAwait(false);
            Concurrency.Require(ifMatch, Concurrency.ETag(user.RowVersion));
            if (user.Status != UserStatus.Deactivated)
            {
                throw AlreadyInState("This account is already active.");
            }

            user.Status = UserStatus.Active;
            user.MustChangePassword = true;
            expires = await mailer.IssueAsync(user, StaffPasswordLinkPurpose.SetUp, callerId, now, token).ConfigureAwait(false);
            audit.Add("staff.reactivate", nameof(User), user.PublicId.ToString(), callerId, Actor,
                after: new { status = "Active" }, note: input.Reason!.Text!.Trim());
            await db.SaveChangesOrFailIfChangedAsync(token).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(token).ConfigureAwait(false);
            etag = Concurrency.ETag(user.RowVersion);
        }, ct).ConfigureAwait(false);
        accessNotifier.Changed(found.PublicId);
        return new StaffReactivated("Active", found.Email!, expires, etag);
    }

    public async Task<StaffPasswordReset> ResetPasswordAsync(Guid id, StaffReasonInput input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        mailer.EnsureCanSend();
        var found = await FindOtherAsync(id, ct).ConfigureAwait(false);
        if (found.Status != UserStatus.Active)
        {
            throw new AppException(ErrorKind.Conflict, StaffErrors.InvalidStateTransition,
                "This account is deactivated. Reactivate it instead.");
        }

        var callerId = CallerId();
        var now = clock.UtcNow.UtcDateTime;
        DateTime expires = default;
        var sessionsEnded = 0;
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async token =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(token).ConfigureAwait(false);
            var user = await db.Set<User>().FirstAsync(u => u.Id == found.Id, token).ConfigureAwait(false);
            user.MustChangePassword = true; // the lockout (LockedUntil) is left alone: it ends on its own
            sessionsEnded = await StaffSessions.EndAllAsync(db, user.Id, now, "PasswordReset", token).ConfigureAwait(false);
            expires = await mailer.IssueAsync(user, StaffPasswordLinkPurpose.Reset, callerId, now, token).ConfigureAwait(false);
            audit.Add("staff.reset-password", nameof(User), user.PublicId.ToString(), callerId, Actor,
                after: new { sessionsEnded }, note: input.Reason!.Text!.Trim());
            await db.SaveChangesAsync(token).ConfigureAwait(false);
            await transaction.CommitIfStartedAsync(token).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
        return new StaffPasswordReset(found.Email!, expires, sessionsEnded);
    }

    // ----- helpers -----

    private string Actor => currentUser.Role ?? StaffRoles.Admin;

    private long CallerId() => currentUser.UserId ?? throw IdentityErrors.SignInRequired();

    /// <summary>Staff accounts, without the built-in "System" account that only signs first-time grants.</summary>
    private IQueryable<User> StaffUsers() =>
        db.Set<User>().Where(u => u.IsStaff && u.Email != FirstAdminSetup.SystemEmail);

    private async Task<User> FindAsync(Guid id, CancellationToken ct) =>
        await StaffUsers().AsNoTracking().FirstOrDefaultAsync(u => u.PublicId == id, ct).ConfigureAwait(false)
        ?? throw AppException.NotFound();

    private async Task<User> FindOtherAsync(Guid id, CancellationToken ct)
    {
        var user = await FindAsync(id, ct).ConfigureAwait(false);
        if (user.Id == currentUser.UserId)
        {
            throw new AppException(ErrorKind.BusinessRule, StaffErrors.SelfActionNotAllowed,
                "You can't do this to your own account. Ask another admin.");
        }

        return user;
    }

    private static AppException AlreadyInState(string message) =>
        new(ErrorKind.Conflict, ErrorCodes.AlreadyInState, message);

    private static string StatusText(UserStatus status) =>
        status == UserStatus.Deactivated ? "Deactivated" : status.ToString();

    private static List<string> Distinct(IEnumerable<string> codes) =>
        codes.Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c.Trim()).Distinct(StringComparer.Ordinal).ToList();

    private async Task<IReadOnlySet<string>> KnownCodesAsync(CancellationToken ct) =>
        (await db.Set<Permission>().Select(p => p.Code).ToListAsync(ct).ConfigureAwait(false)).ToHashSet(StringComparer.Ordinal);

    private async Task EnsurePhoneFreeAsync(string phone, long? exceptUserId, CancellationToken ct)
    {
        if (await StaffUsers().AnyAsync(u => u.PhoneNumber == phone && u.Id != exceptUserId, ct).ConfigureAwait(false))
        {
            throw new AppException(ErrorKind.Conflict, StaffErrors.DuplicatePhone,
                "Another staff member already uses this phone number.");
        }
    }

    private sealed record Grant(StaffPermission Row, string Code);

    private IQueryable<Grant> ActiveGrants(long userId) =>
        from grant in db.Set<StaffPermission>()
        join permission in db.Set<Permission>() on grant.PermissionId equals permission.Id
        where grant.UserId == userId && grant.RevokedAt == null
        select new Grant(grant, permission.Code);

    private async Task GrantAsync(long userId, IEnumerable<string> codes, long grantedBy, DateTime now, CancellationToken ct)
    {
        var list = codes.ToList();
        if (list.Count == 0)
        {
            return;
        }

        var ids = await db.Set<Permission>().Where(p => list.Contains(p.Code)).Select(p => p.Id).ToListAsync(ct)
            .ConfigureAwait(false);
        foreach (var permissionId in ids)
        {
            db.Set<StaffPermission>().Add(new StaffPermission
            {
                UserId = userId, PermissionId = permissionId, GrantedByUserId = grantedBy, GrantedAt = now,
            });
        }
    }

    /// <summary>422 LAST_STAFF_MANAGER unless another active staff member keeps staff.manage.</summary>
    private async Task EnsureAnotherManagerAsync(long losingUserId, CancellationToken ct)
    {
        var another = await (from grant in db.Set<StaffPermission>()
                             join permission in db.Set<Permission>() on grant.PermissionId equals permission.Id
                             join user in db.Set<User>() on grant.UserId equals user.Id
                             where permission.Code == StaffManage && grant.RevokedAt == null
                                   && user.Status == UserStatus.Active && user.Id != losingUserId
                                   && user.Email != FirstAdminSetup.SystemEmail
                             select grant.Id).AnyAsync(ct).ConfigureAwait(false);
        if (!another)
        {
            throw new AppException(ErrorKind.BusinessRule, StaffErrors.LastStaffManager,
                "This is the last active admin who can manage staff. Give another admin that permission first.");
        }
    }

    private Task<int> OpenCasesAsync(long userId, CancellationToken ct) =>
        db.Set<SupportCase>().CountAsync(c => c.AssignedToUserId == userId
                                             && c.Status != CaseStatus.Resolved && c.Status != CaseStatus.Rejected, ct);

    private async Task<Dictionary<long, string>> RolesAsync(IReadOnlyCollection<long> ids, CancellationToken ct)
    {
        var rows = await db.Set<UserRole>().AsNoTracking()
            .Where(r => ids.Contains(r.UserId) && r.RevokedAt == null
                        && (r.RoleId == RoleId.Admin || r.RoleId == RoleId.SupportAgent))
            .Select(r => new { r.UserId, r.RoleId }).ToListAsync(ct).ConfigureAwait(false);
        return rows.GroupBy(r => r.UserId).ToDictionary(g => g.Key,
            g => g.Any(r => r.RoleId == RoleId.Admin) ? StaffRoles.Admin : StaffRoles.SupportAgent);
    }

    private async Task<Dictionary<long, IReadOnlyList<string>>> CurrentPermissionsAsync(IReadOnlyCollection<long> ids,
        CancellationToken ct)
    {
        var rows = await (from grant in db.Set<StaffPermission>().AsNoTracking()
                          join permission in db.Set<Permission>() on grant.PermissionId equals permission.Id
                          where ids.Contains(grant.UserId) && grant.RevokedAt == null
                          select new { grant.UserId, permission.Code, permission.Id }).ToListAsync(ct).ConfigureAwait(false);
        return rows.GroupBy(r => r.UserId).ToDictionary(g => g.Key,
            g => (IReadOnlyList<string>)g.OrderBy(r => r.Id).Select(r => r.Code).ToList());
    }

    private async Task<StaffDetail> DetailOfAsync(User user, CancellationToken ct)
    {
        var role = (await RolesAsync([user.Id], ct).ConfigureAwait(false)).GetValueOrDefault(user.Id, StaffRoles.Admin);
        var permissions = (await CurrentPermissionsAsync([user.Id], ct).ConfigureAwait(false)).GetValueOrDefault(user.Id, []);
        var history = await (from grant in db.Set<StaffPermission>().AsNoTracking()
                             join permission in db.Set<Permission>() on grant.PermissionId equals permission.Id
                             join granter in db.Set<User>() on grant.GrantedByUserId equals granter.Id
                             join revoker in db.Set<User>() on grant.RevokedByUserId equals revoker.Id into revokers
                             from revoker in revokers.DefaultIfEmpty()
                             where grant.UserId == user.Id
                             orderby grant.GrantedAt descending, grant.Id descending
                             select new PermissionChange(permission.Code, grant.GrantedAt, granter.FullName,
                                 grant.RevokedAt, revoker == null ? null : revoker.FullName))
            .ToListAsync(ct).ConfigureAwait(false);
        var openCases = await OpenCasesAsync(user.Id, ct).ConfigureAwait(false);
        return new StaffDetail(user.PublicId, user.FullName, user.Email, user.PhoneNumber, role, permissions,
            StatusText(user.Status), user.LastLoginAt, user.LockedUntil, user.FailedLoginCount, user.MustChangePassword,
            user.Id == currentUser.UserId, history, openCases, Concurrency.ETag(user.RowVersion));
    }
}
