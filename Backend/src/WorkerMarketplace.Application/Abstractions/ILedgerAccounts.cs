using WorkerMarketplace.Core.Payments;

namespace WorkerMarketplace.Application.Abstractions;

/// <summary>
/// Finds a ledger account, making a provider's account on first use. Done by the database in one statement, so it
/// never saves anything else the caller has pending.
/// </summary>
public interface ILedgerAccounts
{
    Task<int> IdOfAsync(LedgerAccountType type, long? providerId, CancellationToken ct);
}
