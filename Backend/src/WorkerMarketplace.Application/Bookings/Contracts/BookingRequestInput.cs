namespace WorkerMarketplace.Application.Bookings.Contracts;

/// <summary>Body of POST /bookings/price-preview: what the customer is about to book.</summary>
public record BookingPreviewRequest(
    Guid? ServiceId,
    Guid? ProviderId,
    Guid? AddressId,
    DateTime? SlotStartUtc,
    DateTime? SlotEndUtc,
    int? Quantity);

/// <summary>
/// Body of POST /bookings: the same as the preview, plus the job details and the total the customer saw. If the
/// total has changed since the preview, the booking is not made.
/// </summary>
public sealed record CreateBookingRequest(
    Guid? ServiceId,
    Guid? ProviderId,
    Guid? AddressId,
    DateTime? SlotStartUtc,
    DateTime? SlotEndUtc,
    int? Quantity,
    string? Description,
    IReadOnlyList<Guid>? UploadIds,
    string? PaymentMethod,
    decimal? ExpectedEstimatedTotal)
    : BookingPreviewRequest(ServiceId, ProviderId, AddressId, SlotStartUtc, SlotEndUtc, Quantity);

/// <summary>Body of POST /bookings/{id}/reject: a reason from the provider-reject list.</summary>
public sealed record RejectRequest(string? ReasonCode, string? Note);

/// <summary>Body of POST /bookings/{id}/assign: the member's user id.</summary>
public sealed record AssignRequest(Guid? MemberUserId);

/// <summary>Body of POST /bookings/{id}/reassign: the new member and an optional note ("Bikash is unwell").</summary>
public sealed record ReassignRequest(Guid? MemberUserId, string? Note);
