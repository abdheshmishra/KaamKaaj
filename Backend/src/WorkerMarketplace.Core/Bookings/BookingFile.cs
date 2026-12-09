using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Bookings;

/// <summary>bkg.BookingFiles — a photo attached to a booking (or, later, to a job request).</summary>
public sealed class BookingFile : CreationAuditedEntity
{
    public long Id { get; set; }
    public long? BookingId { get; set; }

    /// <summary>Photos sent with a request for quotes (quotations step).</summary>
    public long? JobRequestId { get; set; }
    public long FileId { get; set; }
    public BookingFileKind Kind { get; set; }
    public long UploadedByUserId { get; set; }
}
