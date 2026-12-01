namespace WorkerMarketplace.Core.Common;

/// <summary>Rows that also record who last changed them and when.</summary>
public interface IAudited : ICreationAudited
{
    DateTime? UpdatedAt { get; set; }
    long? UpdatedByUserId { get; set; }
}
