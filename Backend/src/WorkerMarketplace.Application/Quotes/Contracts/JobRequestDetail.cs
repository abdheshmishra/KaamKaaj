using WorkerMarketplace.Application.Bookings.Contracts;
using WorkerMarketplace.Core.Quotes;

namespace WorkerMarketplace.Application.Quotes.Contracts;

/// <summary>
/// GET /job-requests/{id}: the customer's request with every answer so far. Providers' phone numbers are never shown
/// before a booking is accepted.
/// </summary>
public sealed record JobRequestDetail(
    Guid PublicId,
    JobRequestStatus Status,
    ServiceRef Service,
    string Description,
    IReadOnlyList<FileRef> Photos,
    RequestAddress Address,
    DateTime? PreferredFromUtc,
    DateTime? PreferredToUtc,
    PreferredTimeOfDay PreferredTimeOfDay,
    decimal? BudgetMin,
    decimal? BudgetMax,
    DateTime ExpiresAtUtc,
    int InvitedCount,
    int DeclinedCount,
    IReadOnlyList<QuoteSummary> Quotes,
    IReadOnlyList<InspectionOfferSummary> InspectionOffers,
    Guid? BookedBookingId,
    IReadOnlyList<string> AllowedActions);

public sealed record FileRef(Guid FileId);

public sealed record RequestAddress(string? Label, string Text);

/// <summary>A provider's latest price for the request.</summary>
public sealed record QuoteSummary(
    Guid QuoteId,
    ProviderRef Provider,
    int LatestVersionNo,
    decimal Total,
    DateTime ValidUntilUtc,
    QuoteVersionStatus Status,
    DateTime? ProposedSlotStartUtc,
    DateTime? ProposedSlotEndUtc);

/// <summary>A provider's offer to come and look first.</summary>
public sealed record InspectionOfferSummary(
    Guid OfferId,
    ProviderRef Provider,
    decimal Fee,
    string TermsText,
    DateTime ProposedSlotStartUtc,
    DateTime ProposedSlotEndUtc,
    DateTime ValidUntilUtc,
    InspectionOfferStatus Status);
