using System.Globalization;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Files.Contracts;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Files;

namespace WorkerMarketplace.Application.Files;

/// <summary>
/// Uploads, attaching uploads to records, and signed viewing links. Files are stored privately; they are reached only
/// through short-lived signed links, and every identity-document link is audited.
/// </summary>
public sealed class FileService(
    IAppDbContext db,
    IClock clock,
    IFileStorage storage,
    IFileScanner scanner,
    IPublicBaseUrl baseUrl,
    FileLinkSigner linkSigner,
    AuditTrail audit,
    IOptions<FilesOptions> options)
{
    public const string FileTooLarge = "FILE_TOO_LARGE";
    public const string UnsupportedType = "UNSUPPORTED_FILE_TYPE";
    public const string UploadInvalid = "UPLOAD_INVALID";
    public const string FileRejected = "FILE_REJECTED";
    public const string FileNotReady = "FILE_NOT_READY";
    private const string ContentPath = "/api/v1/files/content/";

    /// <summary>
    /// POST /uploads. Checks size and real type, removes photo metadata, scans, stores privately and records the file.
    /// A Rejected file is recorded (so attaching it says FILE_REJECTED) but its bytes are never stored.
    /// </summary>
    public async Task<UploadResult> UploadAsync(FilePurpose purpose, string? fileName, byte[] content,
        long uploaderUserId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(content);
        var type = AllowedTypeOf(content, purpose);
        CheckSize(content, type);

        var clean = FileInspector.StripMetadata(content, type);
        var scan = await scanner.ScanAsync(clean, ct).ConfigureAwait(false);
        var now = clock.UtcNow.UtcDateTime;
        var file = new StoredFile
        {
            OriginalFileName = SafeName(fileName),
            ContentType = type,
            SizeBytes = clean.LongLength,
            Sha256 = SHA256.HashData(clean),
            Purpose = purpose,
            Sensitivity = SensitivityOf(purpose),
            UploadedByUserId = uploaderUserId,
            ScanStatus = scan,
        };
        file.StorageKey = StorageKey(file, now);

        if (scan != FileScanStatus.Rejected)
        {
            await storage.SaveAsync(file.StorageKey, clean, ct).ConfigureAwait(false);
        }

        db.Set<StoredFile>().Add(file);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        var attachBefore = now.AddHours(options.Value.UnattachedUploadHours);
        return new UploadResult(file.PublicId, purpose, type, file.SizeBytes, scan, attachBefore);
    }

    /// <summary>
    /// Checks an <c>uploadId</c> sent to attach a file to a record: it must be the caller's own upload, for this
    /// purpose, not deleted, and either not yet expired or already attached to this record. Rejected → FILE_REJECTED.
    /// </summary>
    public async Task<StoredFile> ClaimUploadAsync(Guid uploadId, FilePurpose purpose, long userId,
        long? alreadyAttachedFileId, string field, CancellationToken ct)
    {
        var file = await db.Set<StoredFile>()
            .FirstOrDefaultAsync(f => f.PublicId == uploadId, ct)
            .ConfigureAwait(false);
        var expiredBefore = clock.UtcNow.UtcDateTime.AddHours(-options.Value.UnattachedUploadHours);
        var isUsable = file is not null
                       && file.DeletedAt is null
                       && file.Purpose == purpose
                       && (file.Id == alreadyAttachedFileId
                           || (file.UploadedByUserId == userId && file.CreatedAt >= expiredBefore));
        if (!isUsable)
        {
            throw FieldError(field, UploadInvalid, "That upload can't be used here. Please upload the file again.");
        }

        if (file!.ScanStatus == FileScanStatus.Rejected)
        {
            throw FieldError(field, FileRejected, "That file failed the safety check. Please upload a different file.");
        }

        return file;
    }

    /// <summary>
    /// GET /files/{id}/view-link with the access rules per purpose; anything not allowed looks like "not found".
    /// </summary>
    public async Task<FileLink> ViewLinkAsync(Guid fileId, FileViewer viewer, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(viewer);
        var file = await db.Set<StoredFile>().AsNoTracking()
            .FirstOrDefaultAsync(f => f.PublicId == fileId, ct)
            .ConfigureAwait(false);
        if (file is null || file.DeletedAt is not null || file.ScanStatus == FileScanStatus.Rejected
            || !MayView(file, viewer))
        {
            throw AppException.NotFound();
        }

        if (file.ScanStatus == FileScanStatus.Pending)
        {
            throw new AppException(ErrorKind.Conflict, FileNotReady,
                "This file is still being checked. Try again shortly.");
        }

        if (file.Purpose == FilePurpose.KycDocument
            || (EvidencePurposes.Contains(file.Purpose) && viewer.UserId != file.UploadedByUserId))
        {
            // Every identity-document link is audited (owner and staff alike), and so is staff opening someone's
            // evidence; no content is recorded.
            audit.Add("file.view-link", "File", file.PublicId.ToString(), viewer.UserId, viewer.Role ?? "User",
                after: new { purpose = file.Purpose.ToString() });
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }

        return Link(file);
    }

    /// <summary>Signed link for a file the caller may already see (e.g. a public icon in a catalog answer).</summary>
    public FileLink Link(StoredFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        var expires = LinkExpiry(file.Sensitivity, clock.UtcNow.UtcDateTime);
        var url = baseUrl.BaseUrl.TrimEnd('/') + ContentPath + linkSigner.Sign(file.PublicId, expires);
        return new FileLink(file.PublicId, url, expires);
    }

    /// <summary>
    /// Opens the file behind a signed link; null when the link is forged, expired or the file is gone.
    /// </summary>
    public async Task<(StoredFile File, Stream Content, DateTime ExpiresAt)?> OpenSignedAsync(string token,
        CancellationToken ct)
    {
        if (linkSigner.Read(token) is not var (fileId, expires) || expires <= clock.UtcNow.UtcDateTime)
        {
            return null;
        }

        var file = await db.Set<StoredFile>().AsNoTracking()
            .FirstOrDefaultAsync(f => f.PublicId == fileId, ct)
            .ConfigureAwait(false);
        if (file is null || file.DeletedAt is not null || file.ScanStatus != FileScanStatus.Clean)
        {
            return null;
        }

        var stream = await storage.OpenReadAsync(file.StorageKey, ct).ConfigureAwait(false);
        return stream is null ? null : (file, stream, expires);
    }

    /// <summary>The real content type, if it is allowed for this purpose (PDF only for identity documents).</summary>
    private static string AllowedTypeOf(byte[] content, FilePurpose purpose)
    {
        var type = FileInspector.DetectType(content);
        if (type is not null && (type != FileInspector.Pdf || purpose == FilePurpose.KycDocument))
        {
            return type;
        }

        var message = purpose == FilePurpose.KycDocument
            ? "Please upload a JPEG, PNG or WebP photo, or a PDF."
            : "Please upload a JPEG, PNG or WebP photo.";
        throw new AppException(ErrorKind.UnsupportedMediaType, UnsupportedType, message);
    }

    private static void CheckSize(byte[] content, string type)
    {
        var limit = type == FileInspector.Pdf ? FilesOptions.MaxPdfBytes : FilesOptions.MaxImageBytes;
        if (content.LongLength > limit)
        {
            throw new AppException(ErrorKind.PayloadTooLarge, FileTooLarge,
                $"This file is too large. The limit is {limit / (1024 * 1024)} MB.");
        }
    }

    private static FileSensitivity SensitivityOf(FilePurpose purpose) => purpose switch
    {
        FilePurpose.KycDocument => FileSensitivity.Restricted,
        FilePurpose.ProfilePhoto or FilePurpose.CategoryIcon => FileSensitivity.Public,
        _ => FileSensitivity.Private,
    };

    /// <summary>purpose/year/month/publicId.ext — never derived from the uploaded file name.</summary>
    private static string StorageKey(StoredFile file, DateTime now)
    {
        var folder = file.Purpose.ToString().ToLowerInvariant();
        var extension = FileInspector.Extension(file.ContentType);
        return string.Create(CultureInfo.InvariantCulture,
            $"{folder}/{now:yyyy}/{now:MM}/{file.PublicId:N}{extension}");
    }

    /// <summary>
    /// Public files get longer links that end on the hour, so the same link (and browser cache) is reused for a while.
    /// Private and restricted files get links of a few minutes.
    /// </summary>
    private DateTime LinkExpiry(FileSensitivity sensitivity, DateTime now)
    {
        if (sensitivity != FileSensitivity.Public)
        {
            return now.AddMinutes(options.Value.PrivateLinkMinutes);
        }

        var expires = now.AddHours(options.Value.PublicLinkHours);
        return new DateTime(expires.Year, expires.Month, expires.Day, expires.Hour, 0, 0, DateTimeKind.Utc).AddHours(1);
    }

    private const string DisputesView = "disputes.view";

    private static readonly FilePurpose[] EvidencePurposes =
        [FilePurpose.BookingPhoto, FilePurpose.WorkEvidence, FilePurpose.ChatPhoto, FilePurpose.CaseEvidence];

    private static bool MayView(StoredFile file, FileViewer viewer) => file.Purpose switch
    {
        FilePurpose.ProfilePhoto or FilePurpose.CategoryIcon => true,
        // Owner, or verification staff. Company-admin access to company documents comes with the company module.
        FilePurpose.KycDocument =>
            viewer.UserId == file.UploadedByUserId || viewer.StaffPermissions.Contains("kyc.review"),
        // Job and case evidence: the uploader, or staff who handle disputes (case evidence on AD-10, D-121).
        _ when EvidencePurposes.Contains(file.Purpose) =>
            viewer.UserId == file.UploadedByUserId || viewer.StaffPermissions.Contains(DisputesView),
        _ => viewer.UserId == file.UploadedByUserId,
    };

    private static string? SafeName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var justName = Path.GetFileName(name.Replace('\\', '/'));
        return justName.Length > 255 ? justName[^255..] : justName;
    }

    private static AppException FieldError(string field, string code, string message) =>
        new(ErrorKind.BusinessRule, code, message, new Dictionary<string, string[]> { [field] = [code] });
}
