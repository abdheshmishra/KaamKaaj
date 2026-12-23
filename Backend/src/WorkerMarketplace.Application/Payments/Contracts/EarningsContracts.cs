using WorkerMarketplace.Application.Bookings.Contracts;

namespace WorkerMarketplace.Application.Payments.Contracts;

/// <summary>One booking's money for the provider (FR-PAY-011): gross − commission = net.</summary>
public sealed record EarningRow(
    Guid BookingPublicId,
    string BookingNumber,
    DateTime CompletedAtUtc,
    string Service,
    string Method,
    decimal Gross,
    decimal CommissionPercent,
    decimal Commission,
    decimal Net,
    string PaymentStatus,
    string PayoutStatus,
    DateOnly? PayoutDate,
    MemberRef? Member = null);

/// <summary>Money taken back from the provider (a refund they caused), shown as a negative amount.</summary>
public sealed record EarningDeduction(string Type, string? BookingNumber, decimal Amount, DateOnly? PayoutDate);

public sealed record EarningsPage(
    IReadOnlyList<EarningRow> Items,
    IReadOnlyList<EarningDeduction> Deductions,
    int Page,
    int PageSize,
    int TotalCount,
    EarningsSummary? Summary = null);

public sealed record CashCommissionJob(string BookingNumber, decimal Commission);

public sealed record SettlementLine(DateTime RecordedAtUtc, decimal Amount, string Method, string? Reference);

/// <summary>The coming Friday payout (Friday–Thursday weeks, FR-PAY-022).</summary>
public sealed record NextPayout(
    DateOnly ExpectedDate,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    decimal EstimatedAmount,
    decimal HeldAmount,
    string PayoutAccountStatus);

public sealed record EarningsSummary(
    DateOnly From,
    DateOnly To,
    decimal Gross,
    decimal Commission,
    decimal Net,
    decimal CashCommissionOwed,
    IReadOnlyList<CashCommissionJob> CashCommissionJobs,
    IReadOnlyList<SettlementLine> Settlements,
    NextPayout NextPayout);

public sealed record PayoutListItem(
    Guid PayoutPublicId,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    decimal GrossPayable,
    decimal CashCommissionDeducted,
    decimal RefundRecoveryDeducted,
    decimal Amount,
    string Status,
    string? HoldReason,
    string? TransferReference,
    DateTime? PaidAtUtc,
    string? AccountLast4);

public sealed record PayoutList(IReadOnlyList<PayoutListItem> Items, int Page, int PageSize, int TotalCount);

public sealed record PayoutLine(string BookingNumber, decimal Net);

public sealed record PayoutDeduction(string Type, string? BookingNumber, decimal Amount);

public sealed record PayoutDetail(
    Guid PayoutPublicId,
    string Status,
    decimal Amount,
    IReadOnlyList<PayoutLine> Lines,
    IReadOnlyList<PayoutDeduction> Deductions);

public sealed record MemberJobs(string? Member, int Completed);

public sealed record CompanyReport(
    DateOnly From,
    DateOnly To,
    IReadOnlyList<MemberJobs> JobsCompletedByMember,
    int CancellationsByCompany,
    decimal? AverageRating,
    int RatingCount,
    double? MedianAcceptMinutes,
    double? MedianAssignLeadHours);

// ---------- payout account ----------

public sealed record PayoutAccountInput(
    string? Method,
    string? AccountHolderName,
    string? BankOrWalletName,
    string? BranchName,
    string? AccountNumber);

/// <summary>A payout account as shown to its owner: never the full number.</summary>
public sealed record MaskedPayoutAccount(
    Guid PayoutAccountPublicId,
    string Method,
    string AccountHolderName,
    string BankOrWalletName,
    string? BranchName,
    string AccountNumberMasked,
    string Status,
    bool HolderNameMismatch,
    string? RejectionReason = null);

public sealed record PayoutAccountView(
    MaskedPayoutAccount? Active,
    MaskedPayoutAccount? Pending,
    MaskedPayoutAccount? LastRejected)
{
    /// <summary>For the ETag header; not sent in the body.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string? Etag { get; init; }
}

public sealed record PayoutAccountSaved(MaskedPayoutAccount Pending, string Message, string? Warning)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public string? Etag { get; init; }
}
