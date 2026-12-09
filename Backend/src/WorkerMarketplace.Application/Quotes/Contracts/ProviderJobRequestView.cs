using WorkerMarketplace.Application.Bookings.Contracts;
using WorkerMarketplace.Core.Quotes;

namespace WorkerMarketplace.Application.Quotes.Contracts;

/// <summary>
/// GET /provider/job-requests/{id}: what an invited provider sees. Never the exact address, the customer's phone or
/// other providers' answers.
/// </summary>
public sealed record ProviderJobRequestView(
    Guid PublicId,
    JobRequestStatus Status,
    ServiceRef Service,
    string Description,
    IReadOnlyList<FileRef> Photos,
    JobArea Area,
    CustomerFirstName Customer,
    DateTime? PreferredFromUtc,
    DateTime? PreferredToUtc,
    PreferredTimeOfDay PreferredTimeOfDay,
    decimal? BudgetMin,
    decimal? BudgetMax,
    DateTime ExpiresAtUtc,
    decimal? InspectionFee,
    MyJobRequestResponse MyResponse,
    IReadOnlyList<string> AllowedActions);

/// <summary>The caller's own answer: still pending, a quote, an inspection offer or a decline.</summary>
public sealed record MyJobRequestResponse(
    RecipientResponse Response,
    QuoteVersionView? Quote,
    InspectionOfferView? InspectionOffer);

/// <summary>An open request in the provider's inbox.</summary>
public sealed record OpenJobRequestItem(
    Guid PublicId,
    JobRequestStatus Status,
    ServiceRef Service,
    JobArea Area,
    DateTime? PreferredFromUtc,
    DateTime? PreferredToUtc,
    PreferredTimeOfDay PreferredTimeOfDay,
    decimal? BudgetMax,
    DateTime ExpiresAtUtc,
    RecipientResponse MyResponse);

/// <summary>POST /job-requests/{id}/decline. Both fields are optional.</summary>
public sealed record DeclineJobRequestRequest(string? ReasonCode, string? Note);

public sealed record JobRequestDeclined(Guid JobRequestId, RecipientResponse Response);

/// <summary>POST /job-requests/{id}/inspection-offers. The fee is the service's; the app never sends it.</summary>
public sealed record InspectionOfferInput(
    string? TermsText,
    DateTime? ProposedSlotStartUtc,
    DateTime? ProposedSlotEndUtc);

public sealed record InspectionOfferView(
    Guid OfferId,
    decimal Fee,
    InspectionOfferStatus Status,
    DateTime ValidUntilUtc,
    string TermsText,
    DateTime ProposedSlotStartUtc,
    DateTime ProposedSlotEndUtc);
