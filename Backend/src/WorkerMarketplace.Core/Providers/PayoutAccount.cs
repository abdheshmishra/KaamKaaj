using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Providers;

/// <summary>
/// prv.PayoutAccounts — where a provider's weekly payouts go. The account number is stored encrypted (key outside the
/// database) with only the last 4 digits in clear. Every new or changed account is reviewed before the first payout;
/// payouts are held meanwhile (FR-PAY-020). One Active account per provider.
/// </summary>
public sealed class PayoutAccount : AuditedEntity
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();
    public long ProviderId { get; set; }
    public PayoutMethod Method { get; set; }
    public string AccountHolderName { get; set; } = "";
    public string BankOrWalletName { get; set; } = "";
    public string? BranchName { get; set; }
    public byte[] AccountNumberEncrypted { get; set; } = [];
    public string AccountNumberLast4 { get; set; } = "";

    /// <summary>The holder name differs from the verified name (shown to the reviewer as a warning).</summary>
    public bool HolderNameMismatch { get; set; }

    public PayoutAccountStatus Status { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public enum PayoutMethod
{
    BankTransfer,
    Wallet,
}

public enum PayoutAccountStatus
{
    PendingReview,
    Active,
    Replaced,
    Rejected,
}
