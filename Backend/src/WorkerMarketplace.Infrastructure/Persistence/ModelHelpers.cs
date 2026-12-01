using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace WorkerMarketplace.Infrastructure.Persistence;

/// <summary>Small helpers that apply the database column conventions the same way everywhere.</summary>
internal static class ModelHelpers
{
    /// <summary>Fixed timestamp for seeded rows, so migrations don't change on every build.</summary>
    public static readonly DateTime SeedTimeUtc = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>Status/type columns: the enum name as varchar(30).</summary>
    public static PropertyBuilder<TEnum> IsEnumText<TEnum>(this PropertyBuilder<TEnum> property) =>
        property.HasConversion<string>().HasMaxLength(30).IsUnicode(false);

    /// <summary>Code/phone/status columns are varchar; text people read is nvarchar.</summary>
    public static PropertyBuilder<T> IsCode<T>(this PropertyBuilder<T> property, int maxLength) =>
        property.HasMaxLength(maxLength).IsUnicode(false);

    /// <summary>SQL for <c>[Column] IN ('A', 'B')</c> - used in CHECK constraints.</summary>
    public static string InList(string column, IEnumerable<string> values) =>
        $"[{column}] IN ({string.Join(", ", values.Select(value => $"'{value}'"))})";

    public static string EnumCheck<TEnum>(string column) where TEnum : struct, Enum =>
        InList(column, Enum.GetNames<TEnum>());

    /// <summary>Adds <c>CK_&lt;Table&gt;_&lt;Column&gt;</c> listing the enum names.</summary>
    public static void HasEnumCheck<TEnum>(this TableBuilder table, string column, bool nullable = false)
        where TEnum : struct, Enum
    {
        var allowedValues = EnumCheck<TEnum>(column);
        var condition = nullable ? $"[{column}] IS NULL OR {allowedValues}" : allowedValues;
        table.HasCheckConstraint($"CK_{table.Name}_{column}", condition);
    }

    public static void HasCheck(this TableBuilder table, string column, string sql) =>
        table.HasCheckConstraint($"CK_{table.Name}_{column}", sql);
}
