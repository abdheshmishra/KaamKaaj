using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace WorkerMarketplace.Application.Abstractions;

/// <summary>
/// The database as seen by use cases (D-041). Implemented by the Infrastructure <c>AppDbContext</c>;
/// Application code never references SQL Server directly.
/// </summary>
public interface IAppDbContext
{
#pragma warning disable CA1716 // Same name as DbContext.Set so AppDbContext implements it directly.
    DbSet<TEntity> Set<TEntity>() where TEntity : class;
#pragma warning restore CA1716

    DatabaseFacade Database { get; }

    Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<TEntity> Entry<TEntity>(TEntity entity) where TEntity : class;

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
