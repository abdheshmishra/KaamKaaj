using WorkerMarketplace.Application.Bookings.Contracts;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Quotes;

namespace WorkerMarketplace.Application.Quotes.Contracts;

/// <summary>
/// A price as the provider sends it (first time and every change). Totals are never sent: the server works them out
/// from the lines.
/// </summary>
public sealed record QuoteInput(
    IReadOnlyList<QuoteLineInput>? Items,
    decimal? Discount,
    string? EstimatedDuration,
    DateTime? ValidUntilUtc,
    string? TermsText,
    DateTime? ProposedSlotStartUtc,
    DateTime? ProposedSlotEndUtc);

public sealed record QuoteLineInput(
    string? ItemType,
    string? Description,
    decimal? Quantity,
    string? Unit,
    decimal? UnitPrice);

/// <summary>One version of a quote, exactly as it was sent; it never changes afterwards.</summary>
public sealed record QuoteVersionView(
    Guid QuoteId,
    QuotePurpose Purpose,
    int VersionNo,
    QuoteVersionStatus Status,
    IReadOnlyList<QuoteLineView> Items,
    QuoteSubtotals SubtotalsByType,
    decimal Subtotal,
    decimal Discount,
    decimal Total,
    string? EstimatedDuration,
    DateTime ValidUntilUtc,
    bool IsExpired,
    string? TermsText,
    DateTime? ProposedSlotStartUtc,
    DateTime? ProposedSlotEndUtc,
    DateTime SubmittedAtUtc,
    QuoteDecision Decision);

public sealed record QuoteLineView(
    int LineNo,
    QuoteItemType ItemType,
    string Description,
    decimal Quantity,
    string? Unit,
    decimal UnitPrice,
    decimal Amount);

public sealed record QuoteSubtotals(decimal Labour, decimal Materials, decimal Travel, decimal Other);

/// <summary>Who chose or decided on this version, when, and in which app. All null until then.</summary>
public sealed record QuoteDecision(string? DecidedByRole, DateTime? DecidedAtUtc, DecisionChannel? Channel);

/// <summary>GET /job-requests/{id}/quotes: every provider's prices side by side, with all versions.</summary>
public sealed record QuoteComparison(IReadOnlyList<ComparedQuote> Items);

public sealed record ComparedQuote(
    Guid QuoteId,
    ComparedProvider Provider,
    QuoteVersionView Latest,
    IReadOnlyList<QuoteVersionView> Versions);

public sealed record ComparedProvider(
    Guid PublicId,
    string DisplayName,
    ProviderType Type,
    string? PhotoUrl,
    IReadOnlyList<string> Labels,
    decimal? RatingAverage,
    int RatingCount,
    int CompletedJobCount);

/// <summary>
/// POST /job-requests/{id}/quotes/{quoteId}/select. The time comes from the quote, never from the app.
/// </summary>
public sealed record SelectQuoteRequest(int? VersionNo, string? PaymentMethod);

/// <summary>POST /job-requests/{id}/inspection-offers/{offerId}/select.</summary>
public sealed record SelectInspectionRequest(string? PaymentMethod);

/// <summary>A revised version; on a booking the booking's new state comes with it.</summary>
public sealed record RevisedQuote(QuoteVersionView Quote, BookingSummary? Booking);
