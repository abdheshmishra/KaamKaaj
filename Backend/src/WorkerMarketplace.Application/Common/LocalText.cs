namespace WorkerMarketplace.Application.Common;

/// <summary>Text stored in English and Nepali, shown in the language the app asked for.</summary>
public static class LocalText
{
    /// <summary>The Nepali text when "ne" was asked for and it exists; otherwise the English text.</summary>
    public static string? Pick(string language, string? english, string? nepali) =>
        language == "ne" && !string.IsNullOrWhiteSpace(nepali) ? nepali : english;
}
