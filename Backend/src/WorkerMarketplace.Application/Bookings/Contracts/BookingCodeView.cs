namespace WorkerMarketplace.Application.Bookings.Contracts;

/// <summary>
/// GET /bookings/{id}/otp/{purpose}: the customer's current code. When there is no usable code, <c>Code</c> is null and
/// <c>State</c> says why (Expired or Locked).
/// </summary>
public sealed record BookingCodeView(
    string Purpose,
    string? Code,
    string? State,
    DateTime? ExpiresAtUtc,
    int AttemptsLeft);
