using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Bookings;

/// <summary>
/// bkg.BookingOtps — a 6-digit code the customer reads out to the worker on arrival or when the work is done.
/// Kept encrypted (so the customer's app can show it again) and as an HMAC (to check it). Only one live code per
/// booking and purpose; a used, replaced or locked code stays as a record.
/// </summary>
public sealed class BookingOtp : CreationAuditedEntity
{
    public long Id { get; set; }
    public long BookingId { get; set; }
    public BookingCodePurpose Purpose { get; set; }
    public byte[] CodeEncrypted { get; set; } = [];
    public byte[] CodeHash { get; set; } = [];
    public DateTime ExpiresAt { get; set; }
    public byte AttemptCount { get; set; }
    public byte MaxAttempts { get; set; }
    public DateTime? ConsumedAt { get; set; }
    public long? ConsumedByUserId { get; set; }

    /// <summary>Set when the code is replaced, locked after too many wrong tries, or no longer needed.</summary>
    public DateTime? InvalidatedAt { get; set; }
}
