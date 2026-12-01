using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Infrastructure.Persistence;

/// <summary>
/// Fills the standard columns on save: CreatedAtUtc/CreatedByUserId for new rows,
/// UpdatedAtUtc/UpdatedByUserId for changed rows (DATABASE_SCHEMA §1).
/// </summary>
internal sealed class AuditingInterceptor(IClock clock, ICurrentUser currentUser) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Stamp(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
        InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Stamp(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    internal void Stamp(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var now = clock.UtcNow.UtcDateTime;
        var userId = currentUser.UserId;

        foreach (var entry in context.ChangeTracker.Entries<ICreationAudited>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAtUtc = now;
                entry.Entity.CreatedByUserId ??= userId;
            }
            else if (entry.State == EntityState.Modified && entry.Entity is IAudited audited)
            {
                audited.UpdatedAtUtc = now;
                audited.UpdatedByUserId = userId;
                // Creation details never change after insert.
                entry.Property(nameof(ICreationAudited.CreatedAtUtc)).IsModified = false;
                entry.Property(nameof(ICreationAudited.CreatedByUserId)).IsModified = false;
            }
        }
    }
}
