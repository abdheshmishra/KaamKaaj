using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity;

/// <summary>
/// One-time setup: creates the very first admin (all permissions) when no active staff member can manage staff yet.
/// After that, staff are created only by admins with <c>staff.manage</c>. A permission grant must name a different
/// granting user, so the first grants come from a built-in "System" account that can never sign in.
/// </summary>
public sealed class FirstAdminSetup(IAppDbContext db, IClock clock, AuditTrail audit, IOptions<StaffOptions> options)
{
    public const string SystemEmail = "system@workermarketplace.invalid";

    public async Task<FirstAdminResult> CreateFirstAdminAsync(string fullName, string email, string phone,
        CancellationToken cancellationToken)
    {
        fullName = fullName.Trim();
        email = email.Trim();
        var phoneE164 = CheckInput(fullName, email, phone);

        await EnsureNoStaffManagerAsync(cancellationToken).ConfigureAwait(false);
        if (await db.Set<User>().AnyAsync(u => u.Email == email, cancellationToken).ConfigureAwait(false))
        {
            throw new InvalidOperationException("An account with this email already exists.");
        }

        var now = clock.UtcNow.UtcDateTime;
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async ct =>
        {
            await using var transaction = await db.BeginTransactionIfNoneAsync(ct).ConfigureAwait(false);

            var system = await FindOrAddSystemAccountAsync(ct).ConfigureAwait(false);
            var admin = new User
            {
                FullName = fullName,
                Email = email,
                PhoneNumber = phoneE164,
                IsStaff = true,
                Status = UserStatus.Active,
                MustChangePassword = true,
            };
            db.Set<User>().Add(admin);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);

            var permissionCount = await GrantAdminRoleAndAllPermissionsAsync(admin, system, now, ct)
                .ConfigureAwait(false);
            var (token, expires) = AddSetUpLink(admin, system, now);
            audit.Add("staff.bootstrap", "User", admin.PublicId.ToString(), system.Id, "System",
                new { role = "Admin", permissions = permissionCount });
            await db.SaveChangesAsync(ct).ConfigureAwait(false);

            await transaction.CommitIfStartedAsync(ct).ConfigureAwait(false);
            return new FirstAdminResult(admin.PublicId, token, expires);
        }, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Checks the operator's input and returns the phone number in E.164 form.</summary>
    private static string CheckInput(string fullName, string email, string phone)
    {
        if (fullName.Length is 0 or > 150)
        {
            throw new ArgumentException("Full name is required (at most 150 characters).", nameof(fullName));
        }

        if (email.Length is 0 or > 256 || !email.Contains('@', StringComparison.Ordinal))
        {
            throw new ArgumentException("A valid work email is required.", nameof(email));
        }

        if (!PhoneNumber.TryNormalise(phone, out var phoneE164))
        {
            throw new ArgumentException("A valid Nepal mobile number is required.", nameof(phone));
        }

        return phoneE164;
    }

    private async Task EnsureNoStaffManagerAsync(CancellationToken ct)
    {
        var staffManage = await db.Set<Permission>()
            .SingleAsync(p => p.Code == "staff.manage", ct)
            .ConfigureAwait(false);
        var managerExists = await (from staffPermission in db.Set<StaffPermission>()
                                   join user in db.Set<User>() on staffPermission.UserId equals user.Id
                                   where staffPermission.PermissionId == staffManage.Id
                                         && staffPermission.RevokedAt == null
                                         && user.Status == UserStatus.Active
                                         && user.Email != SystemEmail
                                   select staffPermission.Id).AnyAsync(ct).ConfigureAwait(false);
        if (managerExists)
        {
            throw new InvalidOperationException(
                "An admin who can manage staff already exists. Ask them to create new staff accounts.");
        }
    }

    /// <summary>The built-in account that only "signs" first-time grants: Deactivated, no password, no phone.</summary>
    private async Task<User> FindOrAddSystemAccountAsync(CancellationToken ct)
    {
        var users = db.Set<User>();
        var system = await users.FirstOrDefaultAsync(u => u.Email == SystemEmail, ct).ConfigureAwait(false);
        if (system is not null)
        {
            return system;
        }

        system = new User
        {
            Email = SystemEmail,
            FullName = "System (first-time setup)",
            IsStaff = true,
            Status = UserStatus.Deactivated,
        };
        users.Add(system);
        return system;
    }

    /// <summary>
    /// Gives the admin the Admin role and every permission. Returns the number of permissions granted.
    /// </summary>
    private async Task<int> GrantAdminRoleAndAllPermissionsAsync(User admin, User system, DateTime now,
        CancellationToken ct)
    {
        db.Set<UserRole>().Add(new UserRole
        {
            UserId = admin.Id,
            RoleId = RoleId.Admin,
            GrantedAt = now,
            CreatedByUserId = system.Id,
        });

        var permissionIds = await db.Set<Permission>().Select(p => p.Id).ToListAsync(ct).ConfigureAwait(false);
        foreach (var permissionId in permissionIds)
        {
            db.Set<StaffPermission>().Add(new StaffPermission
            {
                UserId = admin.Id,
                PermissionId = permissionId,
                GrantedByUserId = system.Id,
                GrantedAt = now,
            });
        }

        return permissionIds.Count;
    }

    /// <summary>Adds the set-up link; only its hash is stored. Returns the token to give to the admin.</summary>
    private (string Token, DateTime ExpiresAt) AddSetUpLink(User admin, User system, DateTime now)
    {
        var token = Secrets.NewPasswordLinkToken();
        var expires = now.AddHours(options.Value.PasswordLinkHours);
        db.Set<StaffPasswordLink>().Add(new StaffPasswordLink
        {
            UserId = admin.Id,
            Purpose = StaffPasswordLinkPurpose.SetUp,
            TokenHash = Secrets.HashToken(token),
            ExpiresAt = expires,
            IssuedByUserId = system.Id,
        });
        return (token, expires);
    }
}
