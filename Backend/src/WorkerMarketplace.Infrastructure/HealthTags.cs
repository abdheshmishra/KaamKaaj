namespace WorkerMarketplace.Infrastructure;

public static class HealthTags
{
    /// <summary>Checks that must pass before the API takes traffic (/health/ready).</summary>
    public const string Ready = "ready";
}
