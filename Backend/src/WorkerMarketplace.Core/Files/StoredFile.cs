using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Files;

// File records (SCHEMA_TABLES §10, schema "fil"). The database keeps only facts about a file and a private storage key;
// the bytes live in private storage and are opened only through short-lived links (NFR-SEC-005). Upload endpoints
// arrive in Phase 3 step 2; the table exists now because categories link to an icon file.

public enum FilePurpose
{
    KycDocument,
    BookingPhoto,
    WorkEvidence,
    ChatPhoto,
    CaseEvidence,
    CategoryIcon,
    ProfilePhoto,
}

/// <summary>Who may see the file. Restricted = identity documents (verification staff only).</summary>
public enum FileSensitivity
{
    Public,
    Private,
    Restricted,
}

public enum FileScanStatus
{
    Pending,
    Clean,
    Rejected,
}

/// <summary>fil.Files</summary>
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
    public DateTime? RetentionUntilUtc { get; set; }
    public DateTime? DeletedAtUtc { get; set; }
}
