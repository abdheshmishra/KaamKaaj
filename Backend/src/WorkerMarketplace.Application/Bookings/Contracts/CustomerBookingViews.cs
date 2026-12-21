using System.Text.Json.Serialization;
using WorkerMarketplace.Core.Bookings;

namespace WorkerMarketplace.Application.Bookings.Contracts;

/// <summary>
/// One row of the customer's bookings list. <c>actionNeeded</c> is <c>review-available</c> for a completed job that
/// can still be reviewed; other values are not worked out yet (KI-025).
/// </summary>
public sealed record CustomerBookingItem(
    Guid PublicId,
    string BookingNumber,
    BookingType BookingType,
    BookingStatus Status,
    ServiceRef Service,
    ProviderRef Provider,
    DateTime SlotStartUtc,
    decimal? Amount,
    string? ActionNeeded);

/// <summary>A booking as its customer sees it.</summary>
public sealed record CustomerBookingDetail(
    Guid PublicId,
    string BookingNumber,
    BookingType BookingType,
    BookingStatus Status,
    IReadOnlyList<string> AllowedActions,
    ServiceRef Service,
    decimal? Quantity,
    DateTime SlotStartUtc,
    DateTime SlotEndUtc,
    CustomerAddress Address,
    string? Description,
    IReadOnlyList<BookingPhoto> Photos,
    ProviderRef Provider,
    MemberRef? Member,
    ContactPhones Contact,
    PaymentMethod PaymentMethod,
    CustomerPrice PriceSummary,
    DateTime? ResponseDueAtUtc,
    DateTime? AssignDueAtUtc,
    CancellationInfo? Cancellation,
    DateTime? CompletedAtUtc,
    DateTime? ReviewDueAtUtc,
    bool Reviewed)
{
    /// <summary>When the provider handed in the work (C-18); null until then.</summary>
    public DateTime? WorkSubmittedAtUtc { get; init; }

    /// <summary>The provider's notes from handing in the work, if any (C-18).</summary>
    public string? WorkNotes { get; init; }

    /// <summary>Sent as the ETag header, not in the body.</summary>
    [JsonIgnore]
    public string Etag { get; init; } = "";
}

/// <summary>The address copied into the booking when it was made.</summary>
public sealed record CustomerAddress(string? Label, string Text, int WardId, decimal? Latitude, decimal? Longitude);

/// <summary>
/// Phone numbers, shown only while the job is under way (from acceptance until the work is submitted). Individual
/// workers show their own phone; companies show the company phone and the assigned member's phone.
/// </summary>
public sealed record ContactPhones(string? ProviderPhone, string? MemberPhone, string? CompanyPhone);

public sealed record CustomerPrice(decimal? BaseAmount, decimal? CurrentTotal, decimal? VisitFee);
