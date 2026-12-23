using WorkerMarketplace.Application.Common;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Payments;
using WorkerMarketplace.Core.Providers;

namespace WorkerMarketplace.Application.Trust.Contracts;

// Admin oversight of bookings (API_PAYMENTS_ADMIN_SUPPORT §8, step 10.2, D-116). Admins never see the chat here.

/// <summary>The non-personal filters of GET /admin/bookings (names and phones go in the POST search).</summary>
public sealed record AdminBookingFilter
{
    public IReadOnlyList<BookingStatus> Status { get; init; } = [];
    public IReadOnlyList<BookingType> Type { get; init; } = [];
    public int? CategoryId { get; init; }
    public int? ServiceId { get; init; }
    public int? WardId { get; init; }
    public int? MunicipalityId { get; init; }
    public ProviderType? ProviderType { get; init; }
    public PaymentMethod? PaymentMethod { get; init; }
    public DateOnly? CreatedFrom { get; init; }
    public DateOnly? CreatedTo { get; init; }
    public DateOnly? ScheduledFrom { get; init; }
    public DateOnly? ScheduledTo { get; init; }
    public DateOnly? CompletedFrom { get; init; }
    public DateOnly? CompletedTo { get; init; }
    public DateOnly? CancelledFrom { get; init; }
    public DateOnly? CancelledTo { get; init; }

    /// <summary>Submitted work the customer has not confirmed for at least this many hours.</summary>
    public int? AwaitingConfirmationHours { get; init; }

    /// <summary>Company jobs still without a member that start within this many hours.</summary>
    public int? UnassignedWithinHours { get; init; }

    public bool? HasOpenCase { get; init; }
    public bool? UnpaidCancellationFee { get; init; }
    public bool? Active { get; init; }
    public string Sort { get; init; } = "createdAtUtc:desc";
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}

public sealed record BookingSearchFilters(IReadOnlyList<string>? Status);

public sealed record BookingSearchRequest(string? Q, BookingSearchFilters? Filters, int? Page, int? PageSize);

public sealed record AdminBookingItem(
    Guid BookingPublicId,
    string BookingNumber,
    string BookingType,
    string Service,
    string? CustomerName,
    string ProviderName,
    string? MemberName,
    DateTime SlotStartUtc,
    DateTime CreatedAtUtc,
    string Status,
    decimal? Total,
    string PaymentMethod,
    string? PaymentStatus,
    bool HasOpenCase);

public sealed record AdminBookingList(IReadOnlyList<AdminBookingItem> Items, int Page, int PageSize, int TotalCount);

public sealed record AdminBookingCustomer(Guid UserPublicId, string? Name, string? PhoneMasked, string? Area, string? AddressText);

public sealed record AdminBookingProvider(Guid ProviderPublicId, string DisplayName, string Type, string Status);

public sealed record AdminAssignmentView(string? MemberName, DateTime AssignedAtUtc, bool IsActive, DateTime? EndedAtUtc,
    string? EndReason);

public sealed record AdminBookingParties(AdminBookingCustomer Customer, AdminBookingProvider Provider,
    IReadOnlyList<AdminAssignmentView> Assignments);

public sealed record AdminTimelineItem(string? From, string To, string Action, string ActorRole, string? Reason,
    string? Note, DateTime AtUtc);

public sealed record AdminQuoteVersion(int VersionNo, string Status, decimal Total, DateTime SubmittedAtUtc,
    DateTime? DecidedAtUtc);

public sealed record AdminQuote(Guid QuotePublicId, string Purpose, IReadOnlyList<AdminQuoteVersion> Versions);

public sealed record AdminPrice(
    decimal? Quantity,
    decimal? UnitPrice,
    decimal? VisitFee,
    decimal? InspectionFee,
    decimal? EstimatedTotal,
    decimal? FinalAmount,
    decimal CommissionPercent);

public sealed record AdminPaymentItem(
    Guid PaymentPublicId,
    string Purpose,
    string Method,
    string Status,
    decimal Amount,
    decimal? CashRecordedAmount,
    decimal? CustomerConfirmedAmount,
    string? ReceiptNumber);

public sealed record AdminCancellation(
    DateTime CancelledAtUtc,
    string? ByRole,
    string? ReasonCode,
    string? Note,
    bool? CustomerCaused,
    decimal? Fee,
    string? PolicyCode);

public sealed record RelatedCase(Guid CasePublicId, string CaseNumber, string Type, string Status);

public sealed record RelatedBooking(Guid BookingPublicId, string BookingNumber, string Status);

public sealed record RelatedReview(Guid ReviewPublicId, int Rating, bool Hidden);

public sealed record AdminBookingRelated(
    IReadOnlyList<RelatedCase> Cases,
    RelatedBooking? ParentBooking,
    IReadOnlyList<RelatedBooking> FollowUpBookings,
    IReadOnlyList<RelatedReview> Reviews,
    IReadOnlyList<FlagItem>? FraudFlags);

public sealed record AdminBookingPhoto(long FileId, string Kind);

public sealed record AdminBookingDetail(
    Guid BookingPublicId,
    string BookingNumber,
    string BookingType,
    string Status,
    string Service,
    DateTime CreatedAtUtc,
    DateTime SlotStartUtc,
    DateTime SlotEndUtc,
    string? Description,
    AdminBookingParties Parties,
    IReadOnlyList<AdminTimelineItem> Timeline,
    IReadOnlyList<AdminQuote> Quotes,
    AdminPrice Price,
    IReadOnlyList<AdminPaymentItem>? Payments,
    AdminCancellation? Cancellation,
    string? CompletionMethod,
    DateTime? DisputeWindowEndsUtc,
    AdminBookingRelated Related,
    IReadOnlyList<AdminBookingPhoto> Photos,
    string ChatNote,
    IReadOnlyList<string> AllowedActions,
    string Etag);

public sealed record AdminCancelRequest(ReasonBlock? Reason, bool? CustomerCaused);

public sealed record AdminCancelled(
    Guid PublicId,
    string BookingNumber,
    string Status,
    decimal CancellationFee,
    bool FeePayable,
    IReadOnlyList<string> AllowedActions);

public sealed record CompleteManualRequest(Guid? FollowUpCaseId, ReasonBlock? Reason);

public sealed record ManuallyCompleted(
    Guid PublicId,
    string BookingNumber,
    string Status,
    string CompletionMethod,
    decimal? AmountDue,
    IReadOnlyList<string> AllowedActions);
