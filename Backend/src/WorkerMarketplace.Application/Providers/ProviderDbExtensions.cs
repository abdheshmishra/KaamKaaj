using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Providers;

/// <summary>Saving and transaction helpers shared by the provider services.</summary>
internal static class ProviderDbExtensions
{
    /// <summary>
    /// Saves; if someone else changed the same rows meanwhile, answers "changed, reload and try again".
    /// </summary>
    public static async Task SaveOrReportConflictAsync(this IAppDbContext db, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw Concurrency.Changed();
        }
    }

    /// <summary>Starts a transaction unless one is already open (tests run inside their own transaction).</summary>
    public static async Task<IDbContextTransaction?> BeginTransactionIfNoneAsync(this IAppDbContext db,
        CancellationToken ct) =>
        db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false)
            : null;

    /// <summary>
    /// Marks the provider row as changed, so its ETag changes with any settings change and two devices editing
    /// at the same time conflict.
    /// </summary>
    public static void MarkChanged(this IAppDbContext db, Provider provider) =>
        db.Entry(provider).Property(x => x.DisplayName).IsModified = true;

    /// <summary>Marks the membership row as changed, so its ETag changes with the member's own settings.</summary>
    public static void MarkChanged(this IAppDbContext db, CompanyMember membership) =>
        db.Entry(membership).Property(x => x.IsOnDuty).IsModified = true;
}
