using WorkerMarketplace.Application.Common;

namespace WorkerMarketplace.Application.Trust.Contracts;

// ---------- fraud flags (§10, step 10.4, D-118) ----------

/// <summary>GET /admin/fraud-flags filters (checked by the controller).</summary>
public sealed class AdminFlagFilter
{
    public string? Status { get; init; }
    public string? Source { get; init; }
    public string? FlagType { get; init; }
    public string? TargetType { get; init; }
    public string? Severity { get; init; }
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}

/// <summary>Who or what a flag is about. <c>Type</c> is User, Provider or Booking; <c>Id</c> its public id.</summary>
public sealed record AdminFlagTarget(string Type, Guid Id, string Label);

public sealed record AdminFlagItem(Guid FlagPublicId, AdminFlagTarget Target, string Source, string FlagType,
    string Severity, string Status, DateTime CreatedAtUtc);

public sealed record AdminFlagList(IReadOnlyList<AdminFlagItem> Items, int Page, int PageSize, int TotalCount,
    int OpenCount);

/// <summary>One linked record behind a flag: a cancelled booking, a cash mismatch, failed sign-in codes, a booking.</summary>
public sealed record AdminFlagEvidence(string Kind, Guid? BookingPublicId, string? BookingNumber, string Label,
    DateTime AtUtc);

public sealed record AdminFlagNote(string Body, string? Author, DateTime CreatedAtUtc);

public sealed record AdminFlagEvent(string Action, string? Actor, string? Note, DateTime AtUtc);

public sealed record AdminFlagDetail(
    Guid FlagPublicId,
    IReadOnlyList<AdminFlagTarget> Targets,
    string Source,
    string FlagType,
    string Severity,
    string Status,
    string? Note,
    DateTime CreatedAtUtc,
    DateTime? ResolvedAtUtc,
    string? ResolvedBy,
    string? TargetAccountStatus,
    IReadOnlyList<AdminFlagEvidence> Evidence,
    IReadOnlyList<AdminFlagNote> Notes,
    IReadOnlyList<AdminFlagEvent> History,
    string Etag);

/// <summary>POST /admin/fraud-flags. Targets are public ids; at least one.</summary>
public sealed record AdminFlagCreateRequest(Guid? SubjectUserId, Guid? ProviderId, Guid? BookingId, string? FlagType,
    string? Severity, ReasonBlock? Reason);

public sealed record AdminFlagCreated(Guid FlagPublicId, string Status, string Source);

public sealed record AdminFlagNoteRequest(string? Body);

public sealed record AdminFlagNoteAdded(DateTime CreatedAtUtc);

/// <summary>POST /admin/fraud-flags/{id}/close — outcome Dismissed or Actioned.</summary>
public sealed record AdminFlagCloseRequest(string? Outcome, ReasonBlock? Reason);

public sealed record AdminFlagClosed(string Status, DateTime ResolvedAtUtc);

/// <summary>What one run of the automatic rules raised.</summary>
public sealed record FraudRuleRun(int ManyCancellations, int CashMismatches, int OtpFailures)
{
    public int Total => ManyCancellations + CashMismatches + OtpFailures;
}

// ---------- review moderation ----------

public sealed class AdminReviewFilter
{
    public string? Status { get; init; }
    public string? ReplyStatus { get; init; }
    public int? Rating { get; init; }
    public Guid? ProviderId { get; init; }
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}

public sealed record AdminReviewSearchFilters(IReadOnlyList<string>? Status);

public sealed record AdminReviewSearchRequest(string? Q, AdminReviewSearchFilters? Filters, int? Page, int? PageSize);

/// <summary>The state of a provider's reply in the review list (null when there is none).</summary>
public sealed record AdminReplyState(string Status);

public sealed record AdminReviewItem(Guid ReviewPublicId, DateTime CreatedAtUtc, string Provider, string? Member,
    string? Customer, int Rating, string? Comment, AdminReplyState? Reply, string Status, string BookingNumber);

public sealed record AdminReviewList(IReadOnlyList<AdminReviewItem> Items, int Page, int PageSize, int TotalCount);

public sealed record AdminRatingSummary(decimal? Average, int Count);

public sealed record AdminReviewReply(string Body, DateTime CreatedAtUtc, string Status, string? HiddenReason);

public sealed record AdminModerationEntry(string Action, string? Actor, string? Reason, string? Note, DateTime AtUtc);

public sealed record AdminReviewDetail(
    Guid ReviewPublicId,
    int Rating,
    string? Comment,
    DateTime CreatedAtUtc,
    string Status,
    string? HiddenReason,
    Guid ProviderPublicId,
    string Provider,
    string? Member,
    string? Customer,
    Guid BookingPublicId,
    string BookingNumber,
    AdminReviewReply? Reply,
    AdminRatingSummary ProviderRating,
    IReadOnlyList<AdminModerationEntry> ModerationHistory,
    string Etag);

/// <summary>Hide / unhide a review or a reply. Hiding needs a code from the review-hide list.</summary>
public sealed record AdminReviewActionRequest(ReasonBlock? Reason);

public sealed record AdminReviewHidden(string Status, AdminRatingSummary ProviderRating);

public sealed record AdminReplyHidden(string ReplyStatus);
