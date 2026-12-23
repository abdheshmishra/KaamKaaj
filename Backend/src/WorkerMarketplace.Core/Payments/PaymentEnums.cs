namespace WorkerMarketplace.Core.Payments;

/// <summary>What a payment item is for (pay.Payments.Purpose).</summary>
public enum PaymentPurpose
{
    BookingPayment,
    CancellationFee,
    InspectionFee,
}

/// <summary>
/// pay.Payments.Status. Pending until paid; Failed only when the payment company confirms a failure and the customer
/// abandoned the checkout (FR-PAY-024); CashMismatch until an admin accepts an amount (FR-PAY-002, FR-PAY-019).
/// </summary>
public enum PaymentStatus
{
    Pending,
    Paid,
    Failed,
    CashMismatch,
    Refunded,
    PartiallyRefunded,
}

/// <summary>
/// The online payment company (OD-03b). <see cref="TestGateway"/> is the stand-in used in development and tests
/// until the owner chooses eSewa or Khalti (D-104); it never takes real money.
/// </summary>
public enum PaymentGateway
{
    TestGateway,
    eSewa,
    Khalti,
}

/// <summary>One step with the payment company, kept as it happened (pay.PaymentTransactions.Kind).</summary>
public enum PaymentTransactionKind
{
    Initiate,
    Redirect,
    Callback,
    Verify,
    Refund,
}

/// <summary>
/// pay.LedgerAccounts.AccountType. Platform accounts have no provider; the provider ones exist per provider.
/// </summary>
public enum LedgerAccountType
{
    PaymentClearing,
    CustomerReceivable,
    ProviderPayable,
    ProviderCashCommissionDue,
    PlatformCommission,
    RefundsPayable,
    CashHeldByProvider,
    PlatformBank,
    PlatformRefundExpense,
}

/// <summary>How the platform gets its commission on a booking (D-014).</summary>
public enum CommissionCollection
{
    DeductedFromOnline,
    OwedFromCash,
}

public enum CommissionStatus
{
    Pending,
    Settled,
    Reversed,
}

public enum RefundMethod
{
    ProviderReversal,
    ManualTransfer,
}

public enum RefundStatus
{
    Requested,
    Approved,
    Declined,
    Processed,
    Failed,
}

/// <summary>Who bears a refund or price reduction (FR-PAY-017).</summary>
public enum FaultParty
{
    Provider,
    Platform,
}

public enum PayoutRunStatus
{
    Draft,
    Approved,
    Paid,
    PartlyFailed,
    Cancelled,
}

public enum PayoutStatus
{
    Pending,
    Paid,
    Failed,
    Held,
}

public enum SettlementMethod
{
    DeductedFromPayout,
    BankTransfer,
    Wallet,
    CashAtOffice,
}

public enum ReconciliationExceptionType
{
    MissingOnPlatform,
    MissingAtProvider,
    AmountMismatch,
    StatusMismatch,
    CashMismatch,
}

public enum ReconciliationStatus
{
    Open,
    Resolved,
    Ignored,
}
