using Microsoft.EntityFrameworkCore;

namespace WorkerMarketplace.Infrastructure.Persistence;

/// <summary>
/// The single database context for the modular monolith. Each module keeps its table mappings
/// (<see cref="IEntityTypeConfiguration{TEntity}"/>) in its own folder; they are picked up automatically
/// (DATABASE_SCHEMA §8).
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
