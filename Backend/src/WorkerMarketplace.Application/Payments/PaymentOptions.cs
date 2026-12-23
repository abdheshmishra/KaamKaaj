using WorkerMarketplace.Core.Payments;

namespace WorkerMarketplace.Application.Payments;

/// <summary>Settings for money (section "Payments").</summary>
public sealed class PaymentOptions
{
    public const string SectionName = "Payments";

    /// <summary>
    /// The online payment company. Only the test gateway exists until the owner chooses eSewa or Khalti (OD-03b,
    /// D-104); it never takes real money.
    /// </summary>
    public PaymentGateway Gateway { get; set; } = PaymentGateway.TestGateway;

    /// <summary>Run the daily check that every ledger journal balances.</summary>
    public bool LedgerCheckEnabled { get; set; } = true;

    public int LedgerCheckIntervalHours { get; set; } = 24;
}
