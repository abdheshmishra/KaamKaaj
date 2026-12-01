namespace WorkerMarketplace.Application.Providers;

/// <summary>The name customers see for an individual worker.</summary>
internal static class ProviderDisplayName
{
    /// <summary>
    /// First name and the initial of the last name, for privacy: "Hari Prasad Thapa" becomes "Hari T.".
    /// </summary>
    public static string FromLegalName(string legalFullName)
    {
        var parts = legalFullName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length switch
        {
            0 => "",
            1 => parts[0],
            _ => parts[0] + " " + char.ToUpperInvariant(parts[^1][0]) + ".",
        };
    }
}
