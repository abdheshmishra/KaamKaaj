using WorkerMarketplace.Core.Payments;

namespace WorkerMarketplace.Application.Payments;

/// <summary>Settings for money (section "Payments").</summary>
public sealed class PaymentOptions
{
    public const string SectionName = "Payments";

    /// <summary>
    /// The online payment company. Only the test gateway exists until the owner chooses eSewa or Khalti (OD-03b,
    /// D-104); it works only in Development and never takes real money.
    /// </summary>
    public PaymentGateway Gateway { get; set; } = PaymentGateway.TestGateway;

    /// <summary>
    /// Where the payment company may send the customer back to (the apps' links, the website). A return address must
    /// start with one of these; none are set outside Development until the real addresses exist.
    /// </summary>
    public IList<string> ReturnUrlPrefixes { get; } = [];

    /// <summary>How long a checkout stays open before the customer may start another one.</summary>
    public int CheckoutMinutes { get; set; } = 15;

    /// <summary>The address in front of the test gateway's page links (empty: the same host as the request).</summary>
    public string TestGatewayBaseUrl { get; set; } = "";

    /// <summary>Run the daily check that every ledger journal balances.</summary>
    public bool LedgerCheckEnabled { get; set; } = true;

    public int LedgerCheckIntervalHours { get; set; } = 24;

    /// <summary>Run the daily comparison with the payment company's report (step 9.7).</summary>
    public bool ReconciliationEnabled { get; set; } = true;

    /// <summary>How often the comparison job wakes up; each wake-up compares the days not yet compared.</summary>
    public int ReconciliationIntervalHours { get; set; } = 6;

    /// <summary>How many past days a wake-up looks back for days whose report was missing.</summary>
    public int ReconciliationLookBackDays { get; set; } = 7;
}
