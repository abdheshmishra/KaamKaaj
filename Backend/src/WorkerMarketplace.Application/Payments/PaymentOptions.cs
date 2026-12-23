namespace WorkerMarketplace.Application.Payments;

/// <summary>Settings for money (section "Payments").</summary>
public sealed class PaymentOptions
{
    public const string SectionName = "Payments";

    /// <summary>Run the daily check that every ledger journal balances.</summary>
    public bool LedgerCheckEnabled { get; set; } = true;

    public int LedgerCheckIntervalHours { get; set; } = 24;
}
