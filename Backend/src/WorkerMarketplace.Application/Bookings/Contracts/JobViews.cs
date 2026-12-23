using WorkerMarketplace.Application.Quotes.Contracts;
using WorkerMarketplace.Core.Bookings;

namespace WorkerMarketplace.Application.Bookings.Contracts;

/// <summary>
/// One row of a provider's or company's job list. Lists never show the street, the map pin or a phone number.
/// <c>member</c> and <c>needsAction</c> are filled only in the company list.
/// </summary>
public sealed record JobItem(
    string Kind,
    Guid PublicId,
    string BookingNumber,
    BookingType BookingType,
    BookingStatus Status,
    string Origin,
    ServiceRef Service,
    JobArea Area,
    CustomerFirstName Customer,
    DateTime SlotStartUtc,
    decimal? Amount,
    DateTime? ResponseDueAtUtc,
    bool VisitFeeToCollect,
    IReadOnlyList<string> AllowedActions,
    MemberRef? Member = null,
    string? NeedsAction = null);

public sealed record JobArea(string Municipality, int WardNo);

public sealed record CustomerFirstName(string? FirstName);

/// <summary>
/// A page of jobs. On the first page of the inbox (and the company's "new" list), <c>jobRequests</c> lists the open
/// requests for quotes the provider was invited to answer.
/// </summary>
public sealed record JobList(
    IReadOnlyList<JobItem> Items,
    string? NextCursor,
    bool? OnDuty = null,
    IReadOnlyList<OpenJobRequestItem>? JobRequests = null);

/// <summary>A job as the provider side sees it.</summary>
public sealed record ProviderJobDetail(
    Guid PublicId,
    string BookingNumber,
    BookingType BookingType,
    BookingStatus Status,
    IReadOnlyList<string> AllowedActions,
    ServiceRef Service,
    decimal? Quantity,
    DateTime SlotStartUtc,
    DateTime SlotEndUtc,
    JobAddress Address,
    JobCustomer Customer,
    string? Description,
    IReadOnlyList<BookingPhoto> Photos,
    MemberRef? Member,
    DateTime? AssignDueAtUtc,
    bool AssignmentOverdue,
    ProviderPrice PriceSummary,
    PaymentMethod PaymentMethod,
    CancellationInfo? Cancellation,
    DateTime? ResponseDueAtUtc)
{
    /// <summary>Company jobs: a member's notes that extra work is needed, not priced yet. Empty for individuals.</summary>
    public IReadOnlyList<ExtraWorkNote> OpenExtraWorkFlags { get; init; } = [];

    /// <summary>What is owed on the job and its cash status, from hand-in or for a cancellation fee (step 9.8).</summary>
    public IReadOnlyList<JobPayment> Payments { get; init; } = [];
}

/// <summary>
/// One thing owed on a job. <c>CanRecordCash</c>: the caller does the job, it is cash, unpaid and not recorded yet.
/// </summary>
public sealed record JobPayment(
    WorkerMarketplace.Core.Payments.PaymentPurpose Purpose,
    PaymentMethod Method,
    WorkerMarketplace.Core.Payments.PaymentStatus Status,
    decimal AmountDue,
    decimal? CashRecordedAmount,
    decimal? CustomerConfirmedAmount,
    bool CanRecordCash);

/// <summary>A member's note that extra work is needed (who wrote it and when).</summary>
public sealed record ExtraWorkNote(Guid FlagId, string Note, string? FlaggedBy, DateTime CreatedAtUtc);

/// <summary>
/// Before the job is accepted only the municipality and ward are shown; the street, landmark and pin come after.
/// </summary>
public sealed record JobAddress(string? Text, string Municipality, int WardNo, decimal? Latitude, decimal? Longitude);

/// <summary>The customer's first name; the phone only while the job is under way.</summary>
public sealed record JobCustomer(string? FirstName, string? Phone);

/// <summary>Commission and net amount are shown to the worker or company admin, never to company members.</summary>
public sealed record ProviderPrice(
    decimal? BaseAmount,
    decimal? CurrentTotal,
    decimal? VisitFee,
    decimal? CommissionPercent,
    decimal? EstimatedNet);
