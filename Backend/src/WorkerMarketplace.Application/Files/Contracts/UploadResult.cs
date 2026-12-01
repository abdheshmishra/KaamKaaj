using WorkerMarketplace.Core.Files;

namespace WorkerMarketplace.Application.Files.Contracts;

/// <summary>Answer to POST /uploads. The upload must be attached to a record before <c>ExpiresAtUtc</c>.</summary>
public sealed record UploadResult(
    Guid UploadId,
    FilePurpose Purpose,
    string ContentType,
    long SizeBytes,
    FileScanStatus ScanStatus,
    DateTime ExpiresAtUtc);
