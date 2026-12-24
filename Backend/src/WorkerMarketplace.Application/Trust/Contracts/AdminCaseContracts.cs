using WorkerMarketplace.Application.Common;

namespace WorkerMarketplace.Application.Trust.Contracts;

// Admin and support case handling (API_PAYMENTS_ADMIN_SUPPORT §9 and §16, step 10.3, D-117).

/// <summary>The non-personal filters of GET /admin/cases (names go in the POST search).</summary>
public sealed record AdminCaseFilter
{
    public string Tab { get; init; } = "all";
    public IReadOnlyList<string> Type { get; init; } = [];
    public IReadOnlyList<string> Status { get; init; } = [];
    public string? CategoryCode { get; init; }
    public string? RaisedBy { get; init; }

    /// <summary>A staff member's public id, or "none" for cases nobody has.</summary>
    public string? Assignee { get; init; }
    public bool? SlaAtRisk { get; init; }
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public string Sort { get; init; } = "resolutionDueAtUtc:asc";
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}

public sealed record CaseSearchFilters(IReadOnlyList<string>? Type);

public sealed record CaseSearchRequest(string? Q, CaseSearchFilters? Filters, int? Page, int? PageSize);

public sealed record CaseRaisedBy(string Role, string? FirstName);

public sealed record CaseAgent(Guid UserPublicId, string Name);

/// <summary>An active support agent that cases can be assigned to, with how many open cases they hold.</summary>
public sealed record CaseAgentOption(Guid UserPublicId, string Name, int OpenCases);

public sealed record CaseAgentOptions(IReadOnlyList<CaseAgentOption> Items);

public sealed record AdminCaseItem(
    Guid CasePublicId,
    string CaseNumber,
    string Type,
    string? BookingNumber,
    CaseRaisedBy RaisedBy,
    IReadOnlyList<string> Parties,
    string Status,
    CaseAgent? AssignedAgent,
    string? Recommendation,
    bool Escalated,
    DateTime FirstResponseDueAtUtc,
    DateTime? FirstRespondedAtUtc,
    DateTime ResolutionDueAtUtc,
    bool Overdue,
    bool PaymentsPaused);

public sealed record AdminCaseList(IReadOnlyList<AdminCaseItem> Items, int Page, int PageSize, int TotalCount);

public sealed record CaseRaisedByDetail(string Role, string? Name, DateTime AtUtc);

/// <summary>slaStatus: OnTime, AtRisk (less than one support hour left) or Overdue.</summary>
public sealed record CaseSla(DateTime FirstResponseDueAtUtc, DateTime? FirstRespondedAtUtc, DateTime ResolutionDueAtUtc,
    bool Overdue, string SlaStatus);

/// <summary>
/// kind: InternalNote (staff only), StaffMessage (shown to the parties), PartyMessage. fromRole: Customer,
/// Provider, Support, Admin or System. A photo has a file id and no body.
/// </summary>
public sealed record CaseActivity(string Kind, string FromRole, string? Author, string? Body, Guid? FileId,
    DateTime AtUtc);

/// <summary>One outcome, as sent and as stored in a recommendation.</summary>
public sealed record CaseOutcomeInput(string? Outcome, decimal? Amount, string? FaultParty, string? Details);

public sealed record CaseRecommendationView(string Agent, IReadOnlyList<CaseOutcomeInput> Outcomes, string Note,
    DateTime AtUtc);

/// <summary>Money on the case's booking: what is paid, what can still be refunded, which money outcome fits.</summary>
public sealed record CasePaymentView(
    bool MoneyPaid,
    decimal AmountPaid,
    decimal AmountDue,
    string Method,
    decimal Refundable,
    IReadOnlyList<string> AllowedMoneyOutcomes);

public sealed record AdminCaseDetail(
    Guid CasePublicId,
    string CaseNumber,
    string Type,
    string Status,
    string? Category,
    string? Description,
    string? BookingNumber,
    Guid? BookingPublicId,
    string? BookingStatus,
    CaseRaisedByDetail RaisedBy,
    CaseAgent? AssignedAgent,
    CaseSla Sla,
    bool PaymentsPaused,
    IReadOnlyList<Guid> EvidenceFileIds,
    IReadOnlyList<CaseActivity> Activity,
    IReadOnlyList<CaseRecommendationView> Recommendations,
    DateTime? EscalatedAtUtc,
    DateTime? InfoRequestDueAtUtc,
    DateTime? ResolvedAtUtc,
    CasePaymentView? Payment,
    IReadOnlyList<string> AllowedActions,
    string Etag);

public sealed record CaseRefundView(Guid RefundPublicId, decimal Amount, string FaultParty, string Method,
    string Status, DateTime CreatedAtUtc);

public sealed record CaseEvidence(
    IReadOnlyList<AdminTimelineItem> Timeline,
    IReadOnlyList<AdminQuote> Quotes,
    IReadOnlyList<AdminPaymentItem> Payments,
    IReadOnlyList<CaseRefundView> Refunds,
    AdminCancellation? Cancellation,
    IReadOnlyList<CasePhotoRef> Photos);

public sealed record CasePhotoRef(Guid FileId, string Kind);

public sealed record CaseChatLine(Guid MessageId, string SenderRole, string? SenderName, string? Body, Guid? FileId,
    DateTime SentAtUtc, bool Reported);

public sealed record CaseChat(IReadOnlyList<CaseChatLine> Items, string? NextCursor, string AccessNotice);

public sealed record CaseNoteRequest(string? Body);

public sealed record CaseNoteAdded(Guid NotePublicId, DateTime CreatedAtUtc);

/// <summary>to: Customer, Provider or Both. dueDate: a Kathmandu date, today or later.</summary>
public sealed record CaseInfoRequest(string? To, string? Message, DateOnly? DueDate);

public sealed record CaseInfoRequested(string Status, DateTime? InfoRequestDueAtUtc, bool FirstResponseRecorded);

public sealed record CaseStatusAnswer(string Status);

public sealed record CaseRejectRequest(ReasonBlock? Reason);

public sealed record CaseRejected(string Status, string? BookingStatus, string? CompletionMethod, bool PaymentsPaused);

public sealed record CaseCloseRequest(string? OutcomeNote);

public sealed record CaseAssignRequest(Guid? AgentId, string? Note);

public sealed record CaseAssigned(CaseAgent AssignedAgent, DateTime AssignedAtUtc);

public sealed record CaseBulkAssignRequest(IReadOnlyList<Guid>? CaseIds, Guid? AgentId, string? Note);

public sealed record CaseAssignFailure(Guid CaseId, string Code);

public sealed record CaseBulkAssigned(IReadOnlyList<Guid> Assigned, IReadOnlyList<CaseAssignFailure> Failed);

public sealed record CaseReworkInput(string? Note, DateOnly? TargetDate);

public sealed record CaseResolveRequest(
    IReadOnlyList<CaseOutcomeInput>? Outcomes,
    CaseReworkInput? Rework,
    string? ReasonToParties,
    string? InternalNote);

public sealed record RefundPreview(decimal Amount, string Route, string FaultParty, decimal CommissionReversed,
    decimal ProviderBears, decimal PlatformBears);

public sealed record PriceReductionPreview(decimal Amount, string FaultParty, decimal CustomerPays, decimal ProviderNet,
    decimal PlatformBears);

public sealed record FollowUpPreview(DateOnly TargetDate, string Note);

public sealed record CaseResolutionPreview(
    bool MoneyPaid,
    string FinalBookingStatus,
    IReadOnlyList<RefundPreview> Refunds,
    PriceReductionPreview? PriceReduction,
    FollowUpPreview? FollowUpBooking,
    string LedgerEffect,
    bool PauseLifted);

public sealed record CaseRefundMade(Guid RefundPublicId, decimal Amount, string FaultParty, string Method, string Status);

public sealed record CaseFollowUpBooking(Guid BookingPublicId, string BookingNumber, DateTime SlotStartUtc);

public sealed record CaseResolved(
    string Status,
    string? FinalBookingStatus,
    string? CompletionMethod,
    IReadOnlyList<CaseRefundMade> Refunds,
    PriceReductionPreview? PriceReduction,
    CaseFollowUpBooking? FollowUpBooking);

// ---------- support agent (§16) ----------

/// <summary>Filters of GET /support/cases; the caller's own cases only.</summary>
public sealed record SupportCaseFilter
{
    public string? Tab { get; init; }
    public IReadOnlyList<string> Type { get; init; } = [];
    public string? Sla { get; init; }
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public string Sort { get; init; } = "firstResponseDueAtUtc:asc";
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}

public sealed record SupportCaseItem(
    Guid CasePublicId,
    string CaseNumber,
    string Type,
    string? BookingNumber,
    CaseRaisedBy RaisedBy,
    string Status,
    DateTime FirstResponseDueAtUtc,
    DateTime ResolutionDueAtUtc,
    string SlaStatus,
    DateTime LastUpdateAtUtc);

public sealed record SupportCaseList(IReadOnlyList<SupportCaseItem> Items, int Page, int PageSize, int TotalCount);

public sealed record SupportProviderView(string DisplayName, string Type);

public sealed record SupportTimelineItem(string Status, DateTime AtUtc, string ActorRole);

public sealed record SupportQuoteView(int VersionNo, decimal Total, bool Approved, DateTime AtUtc);

public sealed record SupportPaymentView(string Method, string Status, decimal Amount);

/// <summary>The limited booking view (SP-02): never phone numbers, the full address, documents or other bookings.</summary>
public sealed record SupportBookingView(
    string Service,
    string Status,
    DateTime SlotStartUtc,
    string? Area,
    string? Customer,
    SupportProviderView Provider,
    string? MemberFirstName,
    IReadOnlyList<SupportTimelineItem> Timeline,
    IReadOnlyList<SupportQuoteView> Quotes,
    SupportPaymentView? Payment,
    DateTime? WorkSubmittedAtUtc);

public sealed record SupportCaseDetail(
    Guid CasePublicId,
    string CaseNumber,
    string Type,
    string Status,
    string? Category,
    string? Description,
    IReadOnlyList<Guid> EvidenceFileIds,
    CaseSla Sla,
    bool PaymentsPaused,
    SupportBookingView? Booking,
    IReadOnlyList<CaseActivity> Activity,
    bool ChatAvailable,
    DateTime? EscalatedAtUtc,
    IReadOnlyList<string> AllowedActions);

public sealed record CaseRecommendRequest(IReadOnlyList<CaseOutcomeInput>? Outcomes, string? Reasoning);

public sealed record CaseRecommended(DateTime CreatedAtUtc);

public sealed record CaseEscalateRequest(ReasonBlock? Reason);

public sealed record CaseEscalated(bool Escalated, DateTime EscalatedAtUtc);
