using Microsoft.EntityFrameworkCore.Storage;
using WorkerMarketplace.Application.Abstractions;

namespace WorkerMarketplace.Application.Common;

/// <summary>Transactions that join one the caller already opened (tests run each test inside one).</summary>
public static class DatabaseTransactions
{
    /// <summary>Starts a transaction, or returns null when one is already open.</summary>
    public static async Task<IDbContextTransaction?> BeginTransactionIfNoneAsync(this IAppDbContext db,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(db);
        if (db.Database.CurrentTransaction is not null)
        {
            return null;
        }

        return await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Commits a transaction started by <see cref="BeginTransactionIfNoneAsync"/>; does nothing for null.
    /// </summary>
    public static async Task CommitIfStartedAsync(this IDbContextTransaction? transaction, CancellationToken ct)
    {
        if (transaction is not null)
        {
            await transaction.CommitAsync(ct).ConfigureAwait(false);
        }
    }
}
