namespace WorkerMarketplace.Tests.Races;

/// <summary>
/// A race test: several requests at the very same moment, each on its own database connection, with their changes
/// kept (D-124, KI-023). Skipped unless <c>WM_RACE_DB</c> holds the connection string of a THROWAWAY database built
/// from the scripts (never the development database: rows are left behind).
/// </summary>
public sealed class RaceFactAttribute : FactAttribute
{
    public static string? ConnectionString => Environment.GetEnvironmentVariable("WM_RACE_DB");

    public RaceFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(ConnectionString))
        {
            Skip = "Set WM_RACE_DB to a throwaway database built from Database/Scripts to run race tests.";
        }
    }
}
