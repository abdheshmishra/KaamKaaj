using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Files;
using WorkerMarketplace.Application.Providers;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Communication;
using WorkerMarketplace.Core.Customers;
using WorkerMarketplace.Core.Files;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Trust;

namespace WorkerMarketplace.Application.Operations;

/// <summary>What one run of the data-keeping job removed.</summary>
public sealed record RetentionRun(int UnattachedUploads, int IdempotencyRecords, int RejectedDocuments, int BookingPhotos)
{
    public int Total => UnattachedUploads + IdempotencyRecords + RejectedDocuments + BookingPhotos;
}

/// <summary>
/// The data-keeping job (D-130, NFR-PRV-002, KI-012). Removing a file removes its bytes from storage and marks the
/// row deleted; the row itself stays (D-048), so records that point to it still make sense and say the photo is gone.
/// Saved answers to repeated requests are only a short-lived cache, so their rows are removed. Case evidence, chat
/// text, payments and the audit log are never touched here. Each kind is off when its setting is 0.
/// </summary>
public sealed class DataRetention(IAppDbContext db, IClock clock, IFileStorage storage, IOptions<RetentionOptions> options)
{
    /// <summary>Most files of one kind handled in one run; the rest wait for the next run.</summary>
    public const int BatchSize = 200;

    private static readonly BookingStatus[] EndedStatuses =
        [BookingStatus.Completed, BookingStatus.Cancelled, BookingStatus.Refunded];

    private static readonly CaseStatus[] OpenCaseStatuses =
        [CaseStatus.Open, CaseStatus.UnderReview, CaseStatus.AwaitingInformation];

    public async Task<RetentionRun> RunAsync(CancellationToken ct)
    {
        var settings = options.Value;
        var now = clock.UtcNow.UtcDateTime;

        var unattached = settings.UnattachedUploadDays > 0
            ? await RemoveUnattachedUploadsAsync(now.AddDays(-settings.UnattachedUploadDays), now, ct).ConfigureAwait(false)
            : 0;
        var idempotency = settings.IdempotencyRecordDays > 0
            ? await db.Set<IdempotencyRecord>()
                .Where(r => r.ExpiresAt < now.AddDays(-settings.IdempotencyRecordDays))
                .ExecuteDeleteAsync(ct).ConfigureAwait(false)
            : 0;
        var rejected = settings.RejectedApplicationDocumentDays > 0
            ? await RemoveRejectedDocumentsAsync(now.AddDays(-settings.RejectedApplicationDocumentDays), now, ct)
                .ConfigureAwait(false)
            : 0;
        var bookingPhotos = settings.BookingPhotoDays > 0
            ? await RemoveBookingPhotosAsync(now.AddDays(-settings.BookingPhotoDays), now, ct).ConfigureAwait(false)
            : 0;

        return new RetentionRun(unattached, idempotency, rejected, bookingPhotos);
    }

    /// <summary>
    /// Uploads older than the limit that nothing points to: never attached, or replaced since (an old profile photo).
    /// Photos kept only in a re-review round's saved changes still count as attached.
    /// </summary>
    private async Task<int> RemoveUnattachedUploadsAsync(DateTime uploadedBefore, DateTime now, CancellationToken ct)
    {
        var candidates = await db.Set<StoredFile>()
            .Where(f => f.DeletedAt == null && f.CreatedAt < uploadedBefore)
            .Where(f => !db.Set<BookingFile>().Any(x => x.FileId == f.Id)
                        && !db.Set<KycDocument>().Any(x => x.FileId == f.Id)
                        && !db.Set<ChatMessage>().Any(x => x.FileId == f.Id)
                        && !db.Set<CaseMessage>().Any(x => x.FileId == f.Id)
                        && !db.Set<ServiceCategory>().Any(x => x.IconFileId == f.Id)
                        && !db.Set<CustomerProfile>().Any(x => x.ProfilePhotoFileId == f.Id)
                        && !db.Set<Provider>().Any(x => x.ProfilePhotoFileId == f.Id))
            .OrderBy(f => f.Id)
            .Take(BatchSize)
            .ToListAsync(ct).ConfigureAwait(false);
        if (candidates.Count == 0)
        {
            return 0;
        }

        var inDrafts = await FilesInSavedChangesAsync(ct).ConfigureAwait(false);
        return await RemoveAsync([.. candidates.Where(f => !inDrafts.Contains(f.Id))], now, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Documents of applications rejected before the limit. A file also used by an application that was not rejected
    /// (a later round reusing it) is kept.
    /// </summary>
    private async Task<int> RemoveRejectedDocumentsAsync(DateTime decidedBefore, DateTime now, CancellationToken ct)
    {
        var rejectedFileIds = db.Set<KycDocument>()
            .Where(d => db.Set<ProviderApplication>().Any(a => a.Id == d.ApplicationId
                                                               && a.Status == ApplicationStatus.Rejected
                                                               && a.ReviewedAt < decidedBefore))
            .Select(d => d.FileId);
        var keptFileIds = db.Set<KycDocument>()
            .Where(d => db.Set<ProviderApplication>().Any(a => a.Id == d.ApplicationId
                                                               && a.Status != ApplicationStatus.Rejected))
            .Select(d => d.FileId);

        var files = await db.Set<StoredFile>()
            .Where(f => f.DeletedAt == null && rejectedFileIds.Contains(f.Id) && !keptFileIds.Contains(f.Id))
            .OrderBy(f => f.Id)
            .Take(BatchSize)
            .ToListAsync(ct).ConfigureAwait(false);
        return await RemoveAsync(files, now, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Booking, work and chat photos of bookings that ended before the limit and have no open case. Photos sent with
    /// a request for quotes and case evidence are kept.
    /// </summary>
    private async Task<int> RemoveBookingPhotosAsync(DateTime endedBefore, DateTime now, CancellationToken ct)
    {
        var endedBookingIds = db.Set<Booking>()
            .Where(b => EndedStatuses.Contains(b.Status)
                        && (b.CompletedAt ?? b.CancelledAt ?? b.UpdatedAt ?? b.CreatedAt) < endedBefore
                        && !db.Set<SupportCase>().Any(c => c.BookingId == b.Id && OpenCaseStatuses.Contains(c.Status)))
            .Select(b => b.Id);
        var bookingFileIds = db.Set<BookingFile>()
            .Where(x => x.BookingId != null && endedBookingIds.Contains(x.BookingId.Value))
            .Select(x => x.FileId);
        var chatFileIds = db.Set<ChatMessage>()
            .Where(m => m.FileId != null
                        && db.Set<Conversation>().Any(c => c.Id == m.ConversationId && endedBookingIds.Contains(c.BookingId)))
            .Select(m => m.FileId!.Value);

        var files = await db.Set<StoredFile>()
            .Where(f => f.DeletedAt == null && (bookingFileIds.Contains(f.Id) || chatFileIds.Contains(f.Id)))
            .Where(f => !db.Set<CaseMessage>().Any(x => x.FileId == f.Id))
            .OrderBy(f => f.Id)
            .Take(BatchSize)
            .ToListAsync(ct).ConfigureAwait(false);
        return await RemoveAsync(files, now, ct).ConfigureAwait(false);
    }

    /// <summary>Photo and logo files named in re-review rounds' saved changes (kept in DraftJson until approval).</summary>
    private async Task<HashSet<long>> FilesInSavedChangesAsync(CancellationToken ct)
    {
        var applications = await db.Set<ProviderApplication>().AsNoTracking()
            .Where(a => a.DraftJson != null)
            .ToListAsync(ct).ConfigureAwait(false);
        var ids = new HashSet<long>();
        foreach (var application in applications)
        {
            var draft = ApplicationDraft.ReadFrom(application);
            if (draft.Personal?.PhotoFileId is { } photo)
            {
                ids.Add(photo);
            }

            if (draft.Company?.LogoFileId is { } logo)
            {
                ids.Add(logo);
            }
        }

        return ids;
    }

    private async Task<int> RemoveAsync(List<StoredFile> files, DateTime now, CancellationToken ct)
    {
        foreach (var file in files)
        {
            await storage.DeleteAsync(file.StorageKey, ct).ConfigureAwait(false);
            file.DeletedAt = now;
        }

        if (files.Count > 0)
        {
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }

        return files.Count;
    }
}
