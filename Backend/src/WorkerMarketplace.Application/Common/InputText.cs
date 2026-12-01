namespace WorkerMarketplace.Application.Common;

/// <summary>How free text from requests is stored.</summary>
public static class InputText
{
    /// <summary>Trims the text; empty or blank text becomes null.</summary>
    public static string? TrimOrNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
