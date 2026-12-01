namespace WorkerMarketplace.Application.Providers;

/// <summary>Clean-up of optional text typed by users.</summary>
internal static class InputText
{
    /// <summary>Trimmed text, or null when nothing but spaces was typed.</summary>
    public static string? TrimOrNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
