using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Files;

/// <summary>
/// fil.Files — facts about one uploaded file. The bytes live in private storage and are opened only through
/// short-lived signed links.
/// </summary>
public sealed class StoredFile : AuditedEntity
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.CreateVersion7();

    /// <summary>Path inside private storage — never a public address.</summary>
    public string StorageKey { get; set; } = "";
    public string? OriginalFileName { get; set; }
    public string ContentType { get; set; } = "";
    public long SizeBytes { get; set; }
    public byte[] Sha256 { get; set; } = [];
    public FilePurpose Purpose { get; set; }
    public FileSensitivity Sensitivity { get; set; }
    public long UploadedByUserId { get; set; }
    public FileScanStatus ScanStatus { get; set; } = FileScanStatus.Pending;
    public DateTime? RetentionUntil { get; set; }
    public DateTime? DeletedAt { get; set; }
}
