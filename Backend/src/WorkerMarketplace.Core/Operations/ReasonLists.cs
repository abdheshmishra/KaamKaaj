namespace WorkerMarketplace.Core.Operations;

/// <summary>The reason lists in ops.ReasonCodes.</summary>
public static class ReasonLists
{
    public const string CustomerCancel = "customer-cancel";
    public const string ProviderReject = "provider-reject";
    public const string ProviderCancel = "provider-cancel";
    public const string ProblemReport = "problem-report";
    public const string ContactSupport = "contact-support";
    public const string KycDecision = "kyc-decision";
    public const string RestrictionReason = "restriction";
    public const string ReviewHide = "review-hide";
    public const string Refund = "refund";
    public const string AdminCancel = "admin-cancel";
    public const string QuoteReject = "quote-reject";
    public const string MessageReport = "message-report";
    public const string CompanyMemberUnavailable = "company-member-unavailable";
    public const string SupportEscalation = "support-escalation";

    /// <summary>Reasons the system records itself (never shown as a choice), e.g. a request nobody answered.</summary>
    public const string SystemCancel = "system-cancel";

    public static readonly IReadOnlyList<string> All =
    [
        CustomerCancel, ProviderReject, ProviderCancel, ProblemReport, ContactSupport, KycDecision, RestrictionReason,
        ReviewHide, Refund, AdminCancel, QuoteReject, MessageReport, CompanyMemberUnavailable, SupportEscalation,
        SystemCancel,
    ];
}
