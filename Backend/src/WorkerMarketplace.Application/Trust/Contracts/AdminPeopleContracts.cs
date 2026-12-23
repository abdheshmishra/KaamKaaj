using WorkerMarketplace.Application.Common;

namespace WorkerMarketplace.Application.Trust.Contracts;

// Admin oversight of users, providers and companies (API_PAYMENTS_ADMIN_SUPPORT §7, step 10.2, D-116).

/// <summary>What the caller may see beyond <c>users.view</c>; the server decides, the website only hides tabs.</summary>
public sealed record StaffView(bool Payments, bool Fraud, bool Restrict, bool CancelBookings, bool CompleteManual = false);

// ---------- users ----------

public sealed record UserSearchFilters(
    IReadOnlyList<string>? Role,
    IReadOnlyList<string>? Status,
    string? KycStatus,
    bool? HasOpenFraudFlag,
    DateOnly? JoinedFrom,
    DateOnly? JoinedTo);

public sealed record UserSearchRequest(string? Q, UserSearchFilters? Filters, int? Page, int? PageSize, string? Sort);

public sealed record AdminUserItem(
    Guid UserPublicId,
    string? Name,
    IReadOnlyList<string> Roles,
    string? PhoneMasked,
    string Status,
    string? KycStatus,
    DateTime JoinedAtUtc,
    DateTime? LastActiveAtUtc);

public sealed record AdminUserList(IReadOnlyList<AdminUserItem> Items, int Page, int PageSize, int TotalCount);

public sealed record CurrentRestriction(
    Guid RestrictionId,
    string Level,
    string ReasonCode,
    string? By,
    DateTime SinceUtc,
    DateTime? EndsAtUtc,
    IReadOnlyList<string> Blocks);

public sealed record RestrictionHistoryItem(
    Guid RestrictionId,
    string Level,
    string ReasonCode,
    string Note,
    string? By,
    DateTime SinceUtc,
    DateTime? EndsAtUtc,
    DateTime? LiftedAtUtc,
    string? LiftedBy);

public sealed record UserProviderLink(Guid ProviderPublicId, string Type, string DisplayName, string Status, string Relation);

public sealed record UserBookingsSummary(int AsCustomer, int Active);

public sealed record UserCaseItem(Guid CasePublicId, string CaseNumber, string Type, string Status);

public sealed record UserPayments(decimal UnpaidCancellationFees, int UnpaidCancellationFeeCount);

public sealed record FlagItem(
    Guid FlagPublicId,
    string FlagType,
    string Source,
    string Severity,
    string Status,
    string? Note,
    DateTime CreatedAtUtc);

public sealed record AdminUserDetail(
    Guid UserPublicId,
    string? Name,
    IReadOnlyList<string> Roles,
    string Status,
    string PreferredLanguage,
    string? PhoneMasked,
    DateTime JoinedAtUtc,
    DateTime? LastActiveAtUtc,
    CurrentRestriction? Restriction,
    IReadOnlyList<UserProviderLink> Provider,
    UserBookingsSummary BookingsSummary,
    IReadOnlyList<UserCaseItem>? Cases,
    UserPayments? Payments,
    IReadOnlyList<FlagItem>? Flags,
    IReadOnlyList<RestrictionHistoryItem> RestrictionHistory,
    IReadOnlyList<string> AllowedActions)
{
    public string Etag { get; init; } = "";
}

public sealed record RevealPhoneRequest(ReasonBlock? Reason);

public sealed record RevealedPhone(string PhoneNumber);

public sealed record RestrictUserRequest(ReasonBlock? Reason, bool? TellUser, DateTime? EndsAtUtc);

public sealed record SuspendRequest(ReasonBlock? Reason, bool? TellUser, bool? CancelActiveBookings);

public sealed record LiftRequest(ReasonBlock? Reason);

public sealed record UserRestricted(Guid UserPublicId, string Status, Guid RestrictionId)
{
    public string Etag { get; init; } = "";
}

public sealed record CancelledBookingRef(string BookingNumber, string Status);

public sealed record Suspended(string Status, IReadOnlyList<CancelledBookingRef> CancelledBookings, int ContinuingBookings)
{
    public string Etag { get; init; } = "";
}

public sealed record Reactivated(string Status)
{
    public string Etag { get; init; } = "";
}

// ---------- providers ----------

public sealed record ProviderSearchFilters(
    IReadOnlyList<string>? Type,
    IReadOnlyList<string>? Status,
    int? CategoryId,
    int? WardId);

public sealed record ProviderSearchRequest(string? Q, ProviderSearchFilters? Filters, int? Page, int? PageSize);

public sealed record AdminProviderItem(
    Guid ProviderPublicId,
    string Type,
    string DisplayName,
    string Status,
    decimal? RatingAverage,
    int RatingCount,
    int CompletedJobCount,
    IReadOnlyList<string> Badges,
    int MemberCount);

public sealed record AdminProviderList(IReadOnlyList<AdminProviderItem> Items, int Page, int PageSize, int TotalCount);

public sealed record ProviderOwner(Guid UserPublicId, string? Name, string Status);

public sealed record CompanyMemberView(
    Guid UserPublicId,
    string? Name,
    string MemberRole,
    string Status,
    string? KycStatus,
    bool IsOnDuty);

public sealed record CompanyBlock(
    string LegalName,
    string TradeName,
    string RegistrationNo,
    string PanVatNo,
    string? ContactPhoneMasked,
    IReadOnlyList<CompanyMemberView> Members);

public sealed record BadgeView(Guid BadgePublicId, string Badge, int? CategoryId, DateTime GrantedAtUtc);

public sealed record ProviderServiceView(int ServiceId, string Service, decimal? Rate, string RateStatus, bool IsActive);

public sealed record ProviderEarnings(decimal OnlineUnpaid, decimal HeldForDispute, decimal CashCommissionOwed,
    decimal RefundRecoveryPending);

public sealed record ProviderPayoutAccount(
    Guid PayoutAccountPublicId,
    string AccountNumberMasked,
    string Status,
    bool HolderNameMismatch,
    Guid? PendingReview);

public sealed record AdminProviderDetail(
    Guid ProviderPublicId,
    string Type,
    string DisplayName,
    string Status,
    DateTime? ApprovedAtUtc,
    decimal? RatingAverage,
    int RatingCount,
    int CompletedJobCount,
    ProviderOwner Owner,
    CompanyBlock? Company,
    IReadOnlyList<BadgeView> Badges,
    IReadOnlyList<ProviderServiceView> Services,
    ProviderEarnings? Earnings,
    ProviderPayoutAccount? PayoutAccount,
    int ActiveBookings,
    IReadOnlyList<string> AllowedActions)
{
    public string Etag { get; init; } = "";
}

public sealed record ProviderSuspendRequest(ReasonBlock? Reason, bool? CancelActiveBookings);
