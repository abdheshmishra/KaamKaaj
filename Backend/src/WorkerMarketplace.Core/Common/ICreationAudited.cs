namespace WorkerMarketplace.Core.Common;

/// <summary>
/// Rows that record who created them and when (append-only tables have only these).
/// Filled automatically when saved.
/// </summary>
public interface ICreationAudited
{
    DateTime CreatedAt { get; set; }
    long? CreatedByUserId { get; set; }
}
