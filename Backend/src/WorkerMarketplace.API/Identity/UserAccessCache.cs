using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Infrastructure.Persistence;

namespace WorkerMarketplace.API.Identity;

/// <summary>Keeps each user's access facts in memory for 60 seconds, read from the database on a miss.</summary>
internal sealed class UserAccessCache(IMemoryCache cache) : IUserAccessCache
{
    private static readonly TimeSpan CacheTime = TimeSpan.FromSeconds(60);

    public Task<UserAccess?> GetAsync(Guid userPublicId, IServiceProvider services,
        CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync(Key(userPublicId), entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheTime;
            var db = services.GetRequiredService<AppDbContext>();
            return LoadAsync(db, userPublicId, cancellationToken);
        });

    public void Forget(Guid userPublicId) => cache.Remove(Key(userPublicId));

    private static async Task<UserAccess?> LoadAsync(AppDbContext db, Guid userPublicId, CancellationToken ct)
    {
        var user = await db.Set<User>().AsNoTracking()
            .Where(u => u.PublicId == userPublicId)
            .Select(u => new { u.Id, u.Status, u.IsStaff })
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false);
        if (user is null)
        {
            return null;
        }

        var roles = await db.Set<UserRole>().AsNoTracking()
            .Where(role => role.UserId == user.Id && role.RevokedAt == null)
            .Select(role => role.RoleId)
            .ToListAsync(ct)
            .ConfigureAwait(false);
        var permissions = user.IsStaff
            ? await StaffPermissionCodesAsync(db, user.Id, ct).ConfigureAwait(false)
            : [];
        return new UserAccess(user.Id, user.Status, user.IsStaff, roles, permissions);
    }

    private static Task<List<string>> StaffPermissionCodesAsync(AppDbContext db, long userId, CancellationToken ct) =>
        (from staffPermission in db.Set<StaffPermission>()
         join permission in db.Set<Permission>() on staffPermission.PermissionId equals permission.Id
         where staffPermission.UserId == userId && staffPermission.RevokedAt == null
         select permission.Code).ToListAsync(ct);

    private static string Key(Guid id) => $"user-access:{id}";
}
