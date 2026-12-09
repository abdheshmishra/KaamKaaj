using WorkerMarketplace.Core.Catalog;

namespace WorkerMarketplace.Application.Bookings.Contracts;

/// <summary>The price summary shown before the customer sends a booking request. All amounts are in NPR.</summary>
public sealed record BookingPricePreview(
    PriceBasis PriceBasis,
    decimal UnitPrice,
    int? Quantity,
    string? UnitName,
    IReadOnlyList<PriceLine> Lines,
    decimal EstimatedTotal,
    decimal? VisitFee,
    string? VisitFeeDisclosure,
    bool IsStartingPrice,
    string PaymentTiming,
    CancellationTerms Cancellation,
    int ResponseWindowMinutes,
    DateTime ProviderResponseDueAtUtc);

public sealed record PriceLine(string Label, decimal Amount);

/// <summary>Free to cancel until the provider starts travelling; after that the visit fee is charged.</summary>
public sealed record CancellationTerms(string FreeUntil, decimal FeeAfter);
