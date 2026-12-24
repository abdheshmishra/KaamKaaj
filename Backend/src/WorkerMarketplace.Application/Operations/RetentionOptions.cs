namespace WorkerMarketplace.Application.Operations;

/// <summary>
/// How long the data-keeping job keeps things (D-130, OD-09). Each value is in days; 0 means keep for ever. The two
/// housekeeping values are on from the start; the two that are a legal choice stay 0 until the owner decides OD-09.
/// Admins change them on the settings page (group "retention").
/// </summary>
public sealed class RetentionOptions
{
    public const string Section = "Retention";

    /// <summary>Uploads never attached to anything (or replaced since): their bytes are removed after this many days.</summary>
    public int UnattachedUploadDays { get; set; } = 2;

    /// <summary>Saved answers to repeated requests: rows removed this many days after they stopped being used.</summary>
    public int IdempotencyRecordDays { get; set; } = 7;

    /// <summary>Identity and business documents of a rejected application: removed this many days after the decision.</summary>
    public int RejectedApplicationDocumentDays { get; set; }

    /// <summary>
    /// Booking photos, work photos and chat photos: removed this many days after the booking ended (completed,
    /// cancelled or refunded), never while a case about the booking is open.
    /// </summary>
    public int BookingPhotoDays { get; set; }
}
