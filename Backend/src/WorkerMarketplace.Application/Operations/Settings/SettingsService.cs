using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Operations;

namespace WorkerMarketplace.Application.Operations.Settings;

public sealed record SettingLastChange(string? By, DateTime AtUtc);

public sealed record SettingItem(string Key, string Value, string ValueType, int Min, int Max, string Unit,
    string Description, string DefaultValue, SettingLastChange? LastChanged);

public sealed record SettingGroup(string Group, string Etag, IReadOnlyList<SettingItem> Items);

public sealed record SettingsView(IReadOnlyList<SettingGroup> Groups, IReadOnlyList<ReadOnlySetting> ReadOnly);

public sealed record SettingChange(string? Key, string? Value);

/// <summary>PUT /admin/settings: one group's changes and why.</summary>
public sealed record SettingsSaveRequest(string? Group, IReadOnlyList<SettingChange>? Changes, ReasonBlock? Reason);

public sealed record SettingsSaved(SettingGroup Group, string AppliesTo);

/// <summary>
/// The settings page (API §14, step 10.5, D-119). Values are whole numbers within server-set ranges; a change applies
/// to new items only (items copy the value they used). SQL Server keeps every past value.
/// </summary>
public sealed class SettingsService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IServiceProvider services,
    SettingsCache cache,
    AuditTrail audit)
{
    public const string OutOfRange = "SETTING_OUT_OF_RANGE";

    public async Task<SettingsView> GetAsync(CancellationToken ct)
    {
        var rows = await RowsAsync(ct).ConfigureAwait(false);
        var groups = new List<SettingGroup>();
        foreach (var group in SettingsCatalog.Groups)
        {
            groups.Add(await GroupAsync(group, rows, ct).ConfigureAwait(false));
        }

        return new SettingsView(groups, SettingsCatalog.ReadOnly);
    }

    public async Task<SettingsSaved> SaveAsync(string? ifMatch, SettingsSaveRequest input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var group = input.Group!;
        var rows = await RowsAsync(ct).ConfigureAwait(false);
        Concurrency.Require(ifMatch, ETagOf(group, rows));

        var changes = new List<(SettingDefinition Definition, int Value)>();
        for (var i = 0; i < input.Changes!.Count; i++)
        {
            var change = input.Changes[i];
            var field = $"changes[{i}]";
            var definition = SettingsCatalog.Find(change.Key ?? "");
            if (definition is null)
            {
                throw FieldErrors.Invalid($"{field}.key", SettingsCatalog.ReadOnly.Any(r => r.Key == change.Key) ? "READ_ONLY" : "UNKNOWN_KEY",
                    "This setting can't be changed here.");
            }

            if (definition.Group != group)
            {
                throw FieldErrors.Invalid($"{field}.key", "WRONG_GROUP", $"This setting belongs to the {definition.Group} group.");
            }

            if (!int.TryParse(change.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
                || value < definition.Min || value > definition.Max)
            {
                throw new AppException(ErrorKind.BusinessRule, OutOfRange,
                        $"{definition.Key} must be a whole number from {definition.Min} to {definition.Max}.")
                    .WithDetail("field", $"{field}.value").WithDetail("min", definition.Min).WithDetail("max", definition.Max);
            }

            changes.Add((definition, value));
        }

        // Cross-checks on the values as they will be.
        int Effective(string key) => changes.FirstOrDefault(c => c.Definition.Key == key) is { Definition: not null } hit
            ? hit.Value
            : int.Parse(ValueOf(SettingsCatalog.Find(key)!, rows), CultureInfo.InvariantCulture);
        if (group == "quotes" && Effective("quote.validity-default-days") > Effective("quote.validity-max-days"))
        {
            throw new AppException(ErrorKind.BusinessRule, OutOfRange,
                "The default quote validity can't be longer than the longest allowed.").WithDetail("field", "changes");
        }

        var staffId = currentUser.RequireUserId();
        var reason = input.Reason!.Text!.Trim();
        var before = new Dictionary<string, string>();
        var after = new Dictionary<string, string>();
        foreach (var (definition, value) in changes)
        {
            var text = value.ToString(CultureInfo.InvariantCulture);
            var old = ValueOf(definition, rows);
            if (old == text)
            {
                continue;
            }

            before[definition.Key] = old;
            after[definition.Key] = text;
            var row = await db.Set<SystemSetting>().FirstOrDefaultAsync(s => s.Key == definition.Key, ct).ConfigureAwait(false);
            if (row is null)
            {
                db.Set<SystemSetting>().Add(new SystemSetting
                {
                    Key = definition.Key, Value = text, ValueType = definition.ValueType, Description = definition.Description,
                });
            }
            else
            {
                row.Value = text;
            }
        }

        if (after.Count > 0)
        {
            audit.Add("settings.change", nameof(SystemSetting), group, staffId, currentUser.StaffRole(),
                before: before, after: after, note: reason);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            cache.Refresh();
        }

        var saved = await GroupAsync(group, await RowsAsync(ct).ConfigureAwait(false), ct).ConfigureAwait(false);
        return new SettingsSaved(saved, "new items only");
    }

    internal static bool IsGroup(string? group) => group is not null && SettingsCatalog.Groups.Contains(group);

    private async Task<Dictionary<string, SystemSetting>> RowsAsync(CancellationToken ct) =>
        await db.Set<SystemSetting>().AsNoTracking().ToDictionaryAsync(s => s.Key, StringComparer.Ordinal, ct)
            .ConfigureAwait(false);

    private async Task<SettingGroup> GroupAsync(string group, Dictionary<string, SystemSetting> rows, CancellationToken ct)
    {
        var definitions = SettingsCatalog.All.Where(s => s.Group == group).ToList();
        var editors = rows.Values.Select(r => r.UpdatedByUserId ?? r.CreatedByUserId).OfType<long>().Distinct().ToList();
        var names = await db.Set<User>().AsNoTracking().Where(u => editors.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName ?? u.Email, ct).ConfigureAwait(false);
        var items = definitions.Select(d =>
        {
            var row = rows.GetValueOrDefault(d.Key);
            var by = row?.UpdatedByUserId ?? row?.CreatedByUserId;
            return new SettingItem(d.Key, ValueOf(d, rows), d.ValueType, d.Min, d.Max, d.Unit, d.Description,
                DefaultOf(d),
                row is null ? null : new SettingLastChange(by is { } id ? names.GetValueOrDefault(id) : null, row.UpdatedAt ?? row.CreatedAt));
        }).ToList();
        return new SettingGroup(group, ETagOf(group, rows), items);
    }

    private string ValueOf(SettingDefinition definition, Dictionary<string, SystemSetting> rows) =>
        rows.TryGetValue(definition.Key, out var row) ? row.Value : DefaultOf(definition);

    /// <summary>The configured value (appsettings or code default), used when no value was saved.</summary>
    private string DefaultOf(SettingDefinition definition)
    {
        var monitorType = typeof(IOptionsMonitor<>).MakeGenericType(definition.OptionsType);
        var monitor = services.GetRequiredService(monitorType);
        var current = monitorType.GetProperty(nameof(IOptionsMonitor<object>.CurrentValue))!.GetValue(monitor)!;
        return definition.Read(current).ToString(CultureInfo.InvariantCulture);
    }

    private static string ETagOf(string group, Dictionary<string, SystemSetting> rows)
    {
        var text = new StringBuilder(group);
        foreach (var definition in SettingsCatalog.All.Where(s => s.Group == group))
        {
            if (rows.TryGetValue(definition.Key, out var row))
            {
                text.Append('|').Append(row.Key).Append('=').Append(row.Value).Append('@')
                    .Append((row.UpdatedAt ?? row.CreatedAt).Ticks.ToString(CultureInfo.InvariantCulture));
            }
        }

        return Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())).AsSpan(0, 12));
    }
}
