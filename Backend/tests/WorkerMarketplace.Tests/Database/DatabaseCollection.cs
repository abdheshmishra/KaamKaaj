namespace WorkerMarketplace.Tests.Database;

/// <summary>
/// Real-database tests run one class at a time: they share one SQL Server database, and parallel transactions
/// would block each other.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class DatabaseCollection
{
    public const string Name = "Real database";
}
