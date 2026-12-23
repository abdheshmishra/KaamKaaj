using WorkerMarketplace.Application.Common;

namespace WorkerMarketplace.Application.Payments.Contracts;

// ---------- refunds ----------

public sealed record RefundListItem(
    Guid RefundPublicId,
    string BookingNumber,
    decimal Amount,
    string FaultParty,
    decimal CommissionReversed,
    string Method,
    string? Reference,
    string Status,
    bool RecoverFromProvider,
    string? Recovery,
    DateTime RequestedAtUtc);

public sealed record RefundList(IReadOnlyList<RefundListItem> Items, int Page, int PageSize, int TotalCount);

public sealed record RefundPaymentInfo(Guid PaymentPublicId, string Purpose, decimal Amount, string Method, string Status);

public sealed record TransactionLine(
    string Kind,
    string? GatewayReference,
    string Status,
    decimal? Amount,
    DateTime ReceivedAtUtc);

public sealed record LedgerLine(
    Guid EntryPublicId,
    Guid JournalId,
    string AccountType,
    long? ProviderId,
    decimal Debit,
    decimal Credit,
    string Description,
    bool IsReversal,
    DateTime PostedAtUtc);

public sealed record RefundDetail(
    RefundListItem Refund,
    string? Note,
    RefundPaymentInfo Payment,
    IReadOnlyList<TransactionLine> Transactions,
    IReadOnlyList<LedgerLine> Ledger,
    decimal RecoveredSoFar,
    decimal Remaining)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public string Etag { get; init; } = "";
}

public sealed record RefundDecisionInput(ReasonBlock? Reason);

public sealed record ManualRefundInput(
    string? TransferType,
    string? TransferReference,
    DateOnly? TransferDate,
    decimal? Amount,
    ReasonBlock? Reason);

public sealed record RefundRecovery(string FromProvider, decimal Amount, decimal CommissionReversed, string Status);

public sealed record RefundResult(
    Guid RefundPublicId,
    string Status,
    string FaultParty,
    string? ProviderStatus,
    RefundRecovery? Recovery)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public string Etag { get; init; } = "";
}

// ---------- payments ----------

public sealed record AdminPaymentListItem(
    Guid PaymentPublicId,
    string BookingNumber,
    string Purpose,
    string Method,
    string? OnlineProvider,
    decimal Amount,
    string Status,
    int AttemptCount,
    DateTime? VerifiedAtUtc,
    string? ReceiptNumber);

public sealed record AdminPaymentList(IReadOnlyList<AdminPaymentListItem> Items, int Page, int PageSize, int TotalCount);

public sealed record PaymentSearchFilters(IReadOnlyList<string>? Status);

public sealed record PaymentSearchInput(string? Q, PaymentSearchFilters? Filters, int? Page, int? PageSize);

public sealed record AdminPaymentDetail(
    AdminPaymentListItem Payment,
    Guid BookingPublicId,
    decimal? CashRecordedAmount,
    decimal? CustomerConfirmedAmount,
    DateTime? PaidAtUtc,
    IReadOnlyList<TransactionLine> Transactions,
    IReadOnlyList<LedgerLine> Ledger,
    IReadOnlyList<RefundListItem> Refunds);

public sealed record ResolveExceptionInput(string? Resolution, decimal? AcceptedCashAmount, ReasonBlock? Reason,
    CorrectionInput? Reversal = null);

/// <summary>CorrectWithReversal: which journal of the payment to reverse, and the amount it should have had.</summary>
public sealed record CorrectionInput(Guid? JournalId, decimal? CorrectAmount);

public sealed record ExceptionResolved(
    Guid ExceptionPublicId,
    string Status,
    decimal? CommissionBase,
    IReadOnlyList<Guid> JournalsPosted);

public sealed record ReconciliationRunSummary(DateOnly Date, string OnlineProvider, bool ReportReceived, int? Matched,
    int Exceptions);

public sealed record ReconciliationItem(
    Guid ExceptionPublicId,
    string Type,
    DateOnly RunDate,
    Guid? PaymentPublicId,
    string? BookingNumber,
    string? ProviderTxnRef,
    decimal? PlatformAmount,
    decimal? ProviderAmount,
    decimal? Difference,
    int AgeMinutes,
    string Status,
    string? ResolutionNote,
    string Etag);

public sealed record ReconciliationList(ReconciliationRunSummary? Run, IReadOnlyList<ReconciliationItem> Items, int Page,
    int PageSize, int TotalCount);

public sealed record ReconciliationRunInput(DateOnly? Date);
