namespace WorkerMarketplace.Tests.Database;

/// <summary>
/// A test that needs a real, migrated SQL Server database. Skipped unless the environment variable
/// <c>WM_TEST_DB</c> holds a connection string. Such tests always roll back their changes.
/// </summary>
public sealed class DatabaseFactAttribute : FactAttribute
{
    public static string? ConnectionString => Environment.GetEnvironmentVariable("WM_TEST_DB");

    public DatabaseFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(ConnectionString))
        {
            Skip = "Set WM_TEST_DB to a migrated test database to run this test.";
        }
    }
}

/// <summary>
/// Real-database tests run one class at a time: they share one SQL Server database, and parallel transactions
/// would block each other.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class DatabaseCollection
{
    public const string Name = "Real database";
}
