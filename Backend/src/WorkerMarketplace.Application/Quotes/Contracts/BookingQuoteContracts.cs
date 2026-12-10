using WorkerMarketplace.Application.Bookings.Contracts;
using WorkerMarketplace.Core.Quotes;

namespace WorkerMarketplace.Application.Quotes.Contracts;

/// <summary>
/// POST /bookings/{id}/quotes: a price on a booking — <c>AfterInspection</c>, <c>Initial</c> (the on-site price for a
/// "starting from" service) or <c>ExtraWork</c>. The booking already has its time, so no proposed time is sent.
/// </summary>
public sealed record BookingQuoteInput(
    string? Purpose,
    Guid? ExtraWorkFlagId,
    IReadOnlyList<QuoteLineInput>? Items,
    decimal? Discount,
    string? EstimatedDuration,
    DateTime? ValidUntilUtc,
    string? TermsText,
    DateTime? ProposedSlotStartUtc,
    DateTime? ProposedSlotEndUtc)
{
    /// <summary>The on-site price is sent as "Initial" and kept as OnSite.</summary>
    internal QuotePurpose StoredPurpose() =>
        Purpose == "Initial" ? QuotePurpose.OnSite : Enum.Parse<QuotePurpose>(Purpose!);

    internal QuoteInput AsQuote() =>
        new(Items, Discount, EstimatedDuration, ValidUntilUtc, TermsText, null, null);
}

/// <summary>A price on a booking, with the booking as it is now.</summary>
public sealed record BookingQuoteAnswer(QuoteVersionView Quote, BookingSummary Booking);

/// <summary>GET /bookings/{id}/quotes: every price on the booking with all versions.</summary>
public sealed record BookingQuoteList(IReadOnlyList<BookingQuoteThread> Items, int PendingCount, decimal? CurrentTotal);

public sealed record BookingQuoteThread(
    Guid QuoteId,
    QuotePurpose Purpose,
    QuoteVersionView Latest,
    IReadOnlyList<QuoteVersionView> Versions);

/// <summary>
/// POST /quotes/{id}/versions/{n}/reject. For the main price the customer also chooses what happens next:
/// <c>end</c> (the job ends; an inspection or visit fee may be due) or <c>ask-new-price</c>.
/// </summary>
public sealed record RejectQuoteRequest(string? ReasonCode, string? Note, string? Outcome);

public sealed record RejectedQuote(QuoteVersionView Quote, BookingSummary Booking, string OutcomeText);

/// <summary>
/// POST /quotes/{id}/versions/{n}/withdraw. A reason (provider-cancel list) is needed only when taking the price back
/// cancels the booking.
/// </summary>
public sealed record WithdrawQuoteRequest(string? ReasonCode, string? Note);

public sealed record WithdrawnQuote(QuoteVersionView Quote, BookingSummary? Booking);

/// <summary>POST /bookings/{id}/extra-work-flags: a company member tells the admin more work is needed.</summary>
public sealed record ExtraWorkFlagRequest(string? Note, IReadOnlyList<Guid>? UploadIds);

public sealed record ExtraWorkFlagCreated(Guid FlagId, Guid BookingId, DateTime CreatedAtUtc, bool Resolved);
