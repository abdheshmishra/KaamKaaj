using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Identity;

namespace WorkerMarketplace.Application.Identity;

/// <summary>Reads a user's current roles and staff permissions.</summary>
internal static class UserRoleQueries
{
    /// <summary>Roles not revoked, including roles added in this unit of work but not yet saved.</summary>
    public static async Task<List<RoleId>> ActiveRolesAsync(this IAppDbContext db, long userId, CancellationToken ct)
    {
        var userRoles = db.Set<UserRole>();
        var stored = await userRoles.AsNoTracking()
            .Where(role => role.UserId == userId && role.RevokedAt == null)
            .Select(role => role.RoleId)
            .ToListAsync(ct)
            .ConfigureAwait(false);
        var pending = userRoles.Local
            .Where(role => role.UserId == userId && role.RevokedAt == null)
            .Select(role => role.RoleId);
        return stored.Concat(pending).Distinct().Order().ToList();
    }

    /// <summary>Current (not revoked) staff permission codes, in code order.</summary>
    public static Task<List<string>> StaffPermissionCodesAsync(this IAppDbContext db, long userId,
        CancellationToken ct) =>
        (from staffPermission in db.Set<StaffPermission>()
         join permission in db.Set<Permission>() on staffPermission.PermissionId equals permission.Id
         where staffPermission.UserId == userId && staffPermission.RevokedAt == null
         orderby permission.Code
         select permission.Code).ToListAsync(ct);
}
