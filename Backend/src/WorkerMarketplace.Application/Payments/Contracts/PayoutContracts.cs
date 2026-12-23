using WorkerMarketplace.Application.Common;

namespace WorkerMarketplace.Application.Payments.Contracts;

public sealed record PayoutRunInput(DateOnly? PeriodStart, DateOnly? PeriodEnd);

public sealed record PayoutRunCreated(Guid RunPublicId, string Status, DateOnly PayoutDate, int Lines, int HeldLines,
    decimal TotalAmount);

public sealed record PayoutRunListItem(
    Guid RunPublicId,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    DateOnly PayoutDate,
    string Status,
    int Providers,
    decimal TotalAmount,
    int HeldLines,
    DateTime? ApprovedAtUtc);

public sealed record PayoutRunList(IReadOnlyList<PayoutRunListItem> Items, int Page, int PageSize, int TotalCount);

public sealed record PayoutProvider(Guid ProviderPublicId, string DisplayName, string Type);

public sealed record PayoutLineAccount(Guid PayoutAccountPublicId, string AccountNumberMasked, string Status,
    bool HolderNameMismatch);

public sealed record PayoutRunLine(
    Guid PayoutPublicId,
    PayoutProvider Provider,
    decimal GrossPayable,
    decimal CashCommissionDeducted,
    decimal RefundRecoveryDeducted,
    decimal Amount,
    PayoutLineAccount? Account,
    string Status,
    string? TransferReference,
    string? HoldReason,
    string Etag);

public sealed record PayoutRunDetail(
    Guid RunPublicId,
    string Status,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    DateOnly PayoutDate,
    decimal TotalAmount,
    IReadOnlyList<PayoutRunLine> Lines)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public string Etag { get; init; } = "";
}

public sealed record ApproveRunInput(decimal? ConfirmTotal, ReasonBlock? Reason);

public sealed record RecordTransferInput(string? TransferReference, DateOnly? TransferDate);

public sealed record LineFailedInput(ReasonBlock? Reason);

public sealed record RunStatusResult(string Status, int PaidLines, int FailedLines, int HeldLines)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public string Etag { get; init; } = "";
}

public sealed record LineResult(Guid PayoutPublicId, string Status, DateTime? PaidAtUtc, bool CarriesOver)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public string Etag { get; init; } = "";
}

// ---------- balances and settlements ----------

public sealed record ProviderBalance(
    Guid ProviderPublicId,
    string DisplayName,
    decimal OnlineEarningsUnpaid,
    decimal CashCommissionOwed,
    decimal RefundRecoveryPending,
    decimal HeldForDispute,
    decimal HeldForAccountReview,
    string PayoutAccountStatus,
    decimal NetPosition,
    DateTime? LastPayoutAtUtc);

public sealed record ProviderBalanceList(IReadOnlyList<ProviderBalance> Items, int Page, int PageSize, int TotalCount);

public sealed record OwedCommission(Guid ProviderPublicId, string DisplayName, decimal CashCommissionOwed);

public sealed record SettlementRow(
    Guid SettlementPublicId,
    string Provider,
    decimal Amount,
    string Method,
    string? Reference,
    DateTime RecordedAtUtc);

public sealed record SettlementOverview(IReadOnlyList<OwedCommission> Owed, IReadOnlyList<SettlementRow> Settlements);

public sealed record SettlementInput(Guid? ProviderId, decimal? Amount, string? Method, string? Reference,
    DateOnly? ReceivedOn);

public sealed record SettlementRecorded(Guid SettlementPublicId, decimal RemainingOwed);

// ---------- payout account review ----------

public sealed record PayoutAccountReviewItem(
    Guid PayoutAccountPublicId,
    PayoutProvider Provider,
    string? VerifiedLegalName,
    string Method,
    string AccountHolderName,
    string BankOrWalletName,
    string? BranchName,
    string AccountNumberMasked,
    bool HolderNameMismatch,
    string Status,
    DateTime SubmittedAtUtc,
    decimal HeldPayoutAmount,
    string Etag);

public sealed record PayoutAccountReviewList(IReadOnlyList<PayoutAccountReviewItem> Items, int Page, int PageSize,
    int TotalCount);

public sealed record AccountDecisionInput(ReasonBlock? Reason);

public sealed record AccountDecision(Guid PayoutAccountPublicId, string Status, int ReleasedHeldLines,
    bool ActiveAccountKept);
