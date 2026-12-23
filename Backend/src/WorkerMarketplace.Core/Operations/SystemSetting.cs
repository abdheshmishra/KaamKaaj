using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Operations;

/// <summary>
/// A setting an admin can change (timers, limits). Changes apply to new items only (UX-37): items copy the value
/// they used. SQL Server keeps every past value.
/// </summary>
public sealed class SystemSetting : AuditedEntity
{
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";
    /// <summary>One of <see cref="SettingValueTypes.All"/>.</summary>
    public string ValueType { get; set; } = SettingValueTypes.Whole;
    public string Description { get; set; } = "";
}

/// <summary>The kinds of setting value, as stored (int, decimal, bool, string).</summary>
public static class SettingValueTypes
{
    public const string Whole = "int";
    public const string Number = "decimal";
    public const string YesNo = "bool";
    public const string Text = "string";

    public static readonly IReadOnlyList<string> All = [Whole, Number, YesNo, Text];
}
