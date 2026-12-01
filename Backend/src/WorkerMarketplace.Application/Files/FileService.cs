using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Operations;
using WorkerMarketplace.Core.Common;
using WorkerMarketplace.Core.Files;

namespace WorkerMarketplace.Application.Files;

public sealed record UploadResult(Guid UploadId, FilePurpose Purpose, string ContentType, long SizeBytes,
    FileScanStatus ScanStatus, DateTime ExpiresAtUtc);

/// <summary>Who is asking for a file link: signed-in user (or not) and their current staff permissions.</summary>
public sealed record FileViewer(long? UserId, string? Role, IReadOnlyCollection<string> StaffPermissions);

/// <summary>
/// Uploads, attaching uploads to records, and signed viewing links (API_CONTRACT §10, API_AUTH §5, NFR-SEC-005, T-12, T-15).
/// </summary>
public sealed class FileService(
    IAppDbContext db, IClock clock, IFileStorage storage, IFileScanner scanner, IPublicBaseUrl baseUrl, AuditTrail audit,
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
    public async Task<UploadResult> UploadAsync(FilePurpose purpose, string? fileName, byte[] content, long uploaderUserId,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(content);
        var type = FileInspector.DetectType(content);
        if (type is null || (type == FileInspector.Pdf && purpose != FilePurpose.KycDocument))
        {
            throw new AppException(ErrorKind.UnsupportedMediaType, UnsupportedType,
                purpose == FilePurpose.KycDocument
                    ? "Please upload a JPEG, PNG or WebP photo, or a PDF."
                    : "Please upload a JPEG, PNG or WebP photo.");
        }

        var limit = type == FileInspector.Pdf ? FilesOptions.MaxPdfBytes : FilesOptions.MaxImageBytes;
        if (content.LongLength > limit)
        {
            throw new AppException(ErrorKind.PayloadTooLarge, FileTooLarge,
                $"This file is too large. The limit is {limit / (1024 * 1024)} MB.");
        }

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
            Sensitivity = purpose switch
            {
                FilePurpose.KycDocument => FileSensitivity.Restricted,
                FilePurpose.ProfilePhoto or FilePurpose.CategoryIcon => FileSensitivity.Public,
                _ => FileSensitivity.Private,
            },
            UploadedByUserId = uploaderUserId,
            ScanStatus = scan,
        };
        file.StorageKey = string.Create(CultureInfo.InvariantCulture,
            $"{purpose.ToString().ToLowerInvariant()}/{now:yyyy}/{now:MM}/{file.PublicId:N}{FileInspector.Extension(type)}");

        if (scan != FileScanStatus.Rejected)
        {
            await storage.SaveAsync(file.StorageKey, clean, ct).ConfigureAwait(false);
        }

        db.Set<StoredFile>().Add(file);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return new UploadResult(file.PublicId, purpose, type, file.SizeBytes, scan,
            now.AddHours(options.Value.UnattachedUploadHours));
    }

    /// <summary>
    /// Checks an <c>uploadId</c> sent to attach a file to a record: it must be the caller's own upload, for this purpose,
    /// not deleted, and either not yet expired or already attached to this record. Rejected → FILE_REJECTED.
    /// </summary>
    public async Task<StoredFile> ClaimUploadAsync(Guid uploadId, FilePurpose purpose, long userId, long? alreadyAttachedFileId,
        string field, CancellationToken ct)
    {
        var file = await db.Set<StoredFile>().FirstOrDefaultAsync(f => f.PublicId == uploadId, ct).ConfigureAwait(false);
        var expiredBefore = clock.UtcNow.UtcDateTime.AddHours(-options.Value.UnattachedUploadHours);
        if (file is null || file.DeletedAtUtc is not null || file.Purpose != purpose
            || (file.Id != alreadyAttachedFileId && (file.UploadedByUserId != userId || file.CreatedAtUtc < expiredBefore)))
        {
            throw Invalid(field, UploadInvalid, "That upload can't be used here. Please upload the file again.");
        }

        if (file.ScanStatus == FileScanStatus.Rejected)
        {
            throw Invalid(field, FileRejected, "That file failed the safety check. Please upload a different file.");
        }

        return file;
    }

    /// <summary>GET /files/{id}/view-link with the access rules per purpose; anything not allowed looks like "not found".</summary>
    public async Task<FileLink> ViewLinkAsync(Guid fileId, FileViewer viewer, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(viewer);
        var file = await db.Set<StoredFile>().AsNoTracking().FirstOrDefaultAsync(f => f.PublicId == fileId, ct).ConfigureAwait(false);
        if (file is null || file.DeletedAtUtc is not null || file.ScanStatus == FileScanStatus.Rejected || !MayView(file, viewer))
        {
            throw AppException.NotFound();
        }

        if (file.ScanStatus == FileScanStatus.Pending)
        {
            throw new AppException(ErrorKind.Conflict, FileNotReady, "This file is still being checked. Try again shortly.");
        }

        if (file.Purpose == FilePurpose.KycDocument)
        {
            // Every identity-document link is audited (owner and staff alike); no content is recorded.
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
        var now = clock.UtcNow.UtcDateTime;
        var expires = file.Sensitivity == FileSensitivity.Public
            ? now.AddHours(options.Value.PublicLinkHours)
            : now.AddMinutes(options.Value.PrivateLinkMinutes);
        if (file.Sensitivity == FileSensitivity.Public)
        {
            // Public links end on the hour so the same link (and browser cache) is reused for a while.
            expires = new DateTime(expires.Year, expires.Month, expires.Day, expires.Hour, 0, 0, DateTimeKind.Utc).AddHours(1);
        }

        return new FileLink(file.PublicId, baseUrl.BaseUrl.TrimEnd('/') + ContentPath + Sign(file.PublicId, expires), expires);
    }

    /// <summary>Opens the file behind a signed link; null when the link is forged, expired or the file is gone.</summary>
    public async Task<(StoredFile File, Stream Content, DateTime ExpiresAtUtc)?> OpenSignedAsync(string token, CancellationToken ct)
    {
        if (ReadToken(token) is not var (fileId, expires) || expires <= clock.UtcNow.UtcDateTime)
        {
            return null;
        }

        var file = await db.Set<StoredFile>().AsNoTracking().FirstOrDefaultAsync(f => f.PublicId == fileId, ct).ConfigureAwait(false);
        if (file is null || file.DeletedAtUtc is not null || file.ScanStatus != FileScanStatus.Clean)
        {
            return null;
        }

        var stream = await storage.OpenReadAsync(file.StorageKey, ct).ConfigureAwait(false);
        return stream is null ? null : (file, stream, expires);
    }

    private static bool MayView(StoredFile file, FileViewer viewer) => file.Purpose switch
    {
        FilePurpose.ProfilePhoto or FilePurpose.CategoryIcon => true,
        // Owner, or verification staff. Company-admin access to company documents comes with the company module.
        FilePurpose.KycDocument => viewer.UserId == file.UploadedByUserId || viewer.StaffPermissions.Contains("kyc.review"),
        // Booking/chat/case parties and assigned support are added with those modules; until then only the uploader.
        _ => viewer.UserId == file.UploadedByUserId,
    };

    // ---------- link signing: fileId (16) + expiry ticks (8) + HMAC (16), base64url ----------

    private string Sign(Guid fileId, DateTime expiresAtUtc)
    {
        var payload = new byte[24];
        fileId.TryWriteBytes(payload.AsSpan(0, 16));
        BitConverter.TryWriteBytes(payload.AsSpan(16, 8), expiresAtUtc.Ticks);
        return Base64Url([.. payload, .. Mac(payload)]);
    }

    private (Guid FileId, DateTime ExpiresAtUtc)? ReadToken(string token)
    {
        if (string.IsNullOrEmpty(token) || token.Length > 64)
        {
            return null;
        }

        byte[] bytes;
        try
        {
            var text = token.Replace('-', '+').Replace('_', '/');
            bytes = Convert.FromBase64String(text.PadRight(text.Length + ((4 - (text.Length % 4)) % 4), '='));
        }
        catch (FormatException)
        {
            return null;
        }

        if (bytes.Length != 40 || !CryptographicOperations.FixedTimeEquals(bytes.AsSpan(24), Mac(bytes[..24])))
        {
            return null;
        }

        return (new Guid(bytes.AsSpan(0, 16)), new DateTime(BitConverter.ToInt64(bytes, 16), DateTimeKind.Utc));
    }

    private byte[] Mac(byte[] payload) =>
        HMACSHA256.HashData(Encoding.UTF8.GetBytes("file-link|" + options.Value.LinkSigningKey), payload)[..16];

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static string? SafeName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var justName = Path.GetFileName(name.Replace('\\', '/'));
        return justName.Length > 255 ? justName[^255..] : justName;
    }

    private static AppException Invalid(string field, string code, string message) =>
        new(ErrorKind.BusinessRule, code, message, new Dictionary<string, string[]> { [field] = [code] });
}
