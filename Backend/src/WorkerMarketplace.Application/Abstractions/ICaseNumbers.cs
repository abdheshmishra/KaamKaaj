namespace WorkerMarketplace.Application.Abstractions;

/// <summary>Case numbers come from a database sequence, which plain EF Core does not offer.</summary>
public interface ICaseNumbers
{
    /// <summary>The next case number, e.g. <c>CS-1001</c>. Never repeats, even across failed requests.</summary>
    Task<string> NextCaseNumberAsync(CancellationToken ct);
}
