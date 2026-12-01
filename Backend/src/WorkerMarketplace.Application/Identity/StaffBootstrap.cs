using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity;

/// <summary>
/// One-time setup: creates the very first admin (all permissions) when no active staff member can manage staff yet.
/// After that, staff are created only by admins with <c>staff.manage</c> (FR-AUTH-008). Permission grants must name a
/// different granting user (UX-32), so the first grants come from a built-in, never-sign-in "System" account (D-042).
/// </summary>
public sealed class StaffBootstrap(IAppDbContext db, IClock clock, AuditTrail audit, IOptions<StaffOptions> options)
{
    public const string SystemEmail = "system@workermarketplace.invalid";

    public sealed record FirstAdminResult(Guid UserId, string SetUpToken, DateTime ExpiresAtUtc);

    public async Task<FirstAdminResult> CreateFirstAdminAsync(string fullName, string email, string phone,
        CancellationToken cancellationToken)
    {
        fullName = fullName.Trim();
        email = email.Trim();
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

        var now = clock.UtcNow.UtcDateTime;
        var staffManage = await db.Set<Permission>().SingleAsync(p => p.Code == "staff.manage", cancellationToken)
            .ConfigureAwait(false);
        var managerExists = await (from sp in db.Set<StaffPermission>()
                                   join u in db.Set<User>() on sp.UserId equals u.Id
                                   where sp.PermissionId == staffManage.Id && sp.RevokedAtUtc == null
                                         && u.Status == UserStatus.Active && u.Email != SystemEmail
                                   select sp.Id).AnyAsync(cancellationToken).ConfigureAwait(false);
        if (managerExists)
        {
            throw new InvalidOperationException("An admin who can manage staff already exists. Ask them to create new staff accounts.");
        }

        if (await db.Set<User>().AnyAsync(u => u.Email == email, cancellationToken).ConfigureAwait(false))
        {
            throw new InvalidOperationException("An account with this email already exists.");
        }

        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async ct =>
        {
            await using IDbContextTransaction? transaction = db.Database.CurrentTransaction is null
                ? await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false)
                : null;

            var users = db.Set<User>();
            var system = await users.FirstOrDefaultAsync(u => u.Email == SystemEmail, ct).ConfigureAwait(false);
            if (system is null)
            {
                // Built-in account that only "signs" first-time grants. It is Deactivated and has no password or phone.
                system = new User { Email = SystemEmail, FullName = "System (first-time setup)", IsStaff = true, Status = UserStatus.Deactivated };
                users.Add(system);
            }

            var admin = new User
            {
                FullName = fullName, Email = email, PhoneNumber = phoneE164, IsStaff = true,
                Status = UserStatus.Active, MustChangePassword = true,
            };
            users.Add(admin);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);

            db.Set<UserRole>().Add(new UserRole { UserId = admin.Id, RoleId = RoleId.Admin, GrantedAtUtc = now, CreatedByUserId = system.Id });
            var permissionIds = await db.Set<Permission>().Select(p => p.Id).ToListAsync(ct).ConfigureAwait(false);
            foreach (var permissionId in permissionIds)
            {
                db.Set<StaffPermission>().Add(new StaffPermission
                {
                    UserId = admin.Id, PermissionId = permissionId, GrantedByUserId = system.Id, GrantedAtUtc = now,
                });
            }

            var token = Secrets.NewPasswordLinkToken();
            var expires = now.AddHours(options.Value.PasswordLinkHours);
            db.Set<StaffPasswordLink>().Add(new StaffPasswordLink
            {
                UserId = admin.Id, Purpose = StaffPasswordLinkPurpose.SetUp, TokenHash = Secrets.HashToken(token),
                ExpiresAtUtc = expires, IssuedByUserId = system.Id,
            });
            audit.Add("staff.bootstrap", "User", admin.PublicId.ToString(), system.Id, "System",
                new { role = "Admin", permissions = permissionIds.Count });
            await db.SaveChangesAsync(ct).ConfigureAwait(false);

            if (transaction is not null)
            {
                await transaction.CommitAsync(ct).ConfigureAwait(false);
            }

            return new FirstAdminResult(admin.PublicId, token, expires);
        }, cancellationToken).ConfigureAwait(false);
    }
}
