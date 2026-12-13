namespace WorkerMarketplace.Infrastructure.Persistence.Configurations.Trust;

/// <summary>Shared settings for the support case tables (schema "trs").</summary>
internal static class TrustTables
{
    public const string Schema = "trs";

    /// <summary>
    /// Numbers for <c>CS-1001</c>, <c>CS-1002</c>, ... — a database sequence, so two cases never share one.
    /// </summary>
    public const string CaseNumberSequence = "CaseNumberSeq";
    public const long FirstCaseNumber = 1001;
}
