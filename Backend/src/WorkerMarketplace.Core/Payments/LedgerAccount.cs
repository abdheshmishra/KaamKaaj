namespace WorkerMarketplace.Core.Payments;

/// <summary>
/// pay.LedgerAccounts — one account of the platform's books. Platform accounts have no provider; provider accounts
/// (what the platform owes them, what they owe, the cash they hold) are made on first use, one per type and provider.
/// </summary>
public sealed class LedgerAccount
{
    public int Id { get; set; }
    public LedgerAccountType AccountType { get; set; }
    public long? ProviderId { get; set; }

    /// <summary>Accounts that belong to one provider; the rest are the platform's own.</summary>
    public static bool IsProviderAccount(LedgerAccountType type) =>
        type is LedgerAccountType.ProviderPayable or LedgerAccountType.ProviderCashCommissionDue
            or LedgerAccountType.CashHeldByProvider;
}
