using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Identity;

/// <summary>Shared settings for the sign-in and access tables (schema "idn").</summary>
internal static class IdentityTables
{
    public const string Schema = "idn";

    /// <summary>Maps an append-only table and declares its trigger (EF then avoids SQL that triggers break).</summary>
    public static void AppendOnly<T>(
        EntityTypeBuilder<T> builder,
        string table,
        Action<TableBuilder<T>>? configure = null)
        where T : class =>
        builder.ToTable(table, Schema, t =>
        {
            t.HasTrigger(AppendOnlyTables.Get(Schema, table).TriggerName);
            configure?.Invoke(t);
        });
}
