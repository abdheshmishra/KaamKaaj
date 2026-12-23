namespace WorkerMarketplace.Application.Abstractions;

/// <summary>Receipt numbers <c>RC-10001</c>… from the database sequence (T-17): unique and increasing.</summary>
public interface IReceiptNumbers
{
    Task<string> NextReceiptNumberAsync(CancellationToken ct);
}
