using System.Reflection;
using Microsoft.Extensions.Options;

namespace WorkerMarketplace.Application.Operations.Settings;

/// <summary>
/// <see cref="IOptions{TOptions}"/> for an options class with admin settings: a copy of the configured values with the
/// saved settings applied, rebuilt when the settings change. Code that reads <c>options.Value</c> when it needs a value
/// gets the current one; nothing else changes for it.
/// </summary>
public sealed class SettingsBackedOptions<T>(IOptionsMonitor<T> configured, SettingsCache cache) : IOptions<T>
    where T : class
{
    private static readonly MethodInfo Clone =
        typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static readonly SettingDefinition[] Definitions = [.. SettingsCatalog.For(typeof(T))];
    private (long Version, T Value)? _built;

    public T Value
    {
        get
        {
            var snapshot = cache.Current();
            if (_built is { } built && built.Version == snapshot.Version)
            {
                return built.Value;
            }

            var copy = (T)Clone.Invoke(configured.CurrentValue, null)!;
            foreach (var definition in Definitions)
            {
                if (snapshot.Values.TryGetValue(definition.Key, out var value))
                {
                    definition.Write(copy, value);
                }
            }

            _built = (snapshot.Version, copy);
            return copy;
        }
    }
}
