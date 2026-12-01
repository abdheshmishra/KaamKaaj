using System.ComponentModel.DataAnnotations;
using WorkerMarketplace.Core.Files;

namespace WorkerMarketplace.Application.Files;

/// <summary>Private storage for file bytes (D-046). Keys are never public addresses.</summary>
public interface IFileStorage
{
    Task SaveAsync(string storageKey, byte[] content, CancellationToken cancellationToken);

    /// <summary>Null when the object doesn't exist.</summary>
    Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken);
}

/// <summary>Virus scanning (D-046). Returns Clean, Rejected, or Pending when no scanner is configured.</summary>
public interface IFileScanner
{
    Task<FileScanStatus> ScanAsync(byte[] content, CancellationToken cancellationToken);
}

/// <summary>The API's public address (e.g. https://api.example.com), used to build file links.</summary>
public interface IPublicBaseUrl
{
    string BaseUrl { get; }
}

/// <summary>Signed, read-only link to a file (API_CONTRACT §10).</summary>
public sealed record FileLink(Guid FileId, string Url, DateTime ExpiresAtUtc);

/// <summary>Files settings. Section "Files".</summary>
public sealed class FilesOptions
{
    public const string Section = "Files";

    /// <summary>Secret key that signs file links (HMAC-SHA256). User-secrets / environment only; at least 32 characters.</summary>
    [Required, MinLength(32)]
    public string LinkSigningKey { get; set; } = "";

    /// <summary>Folder for the local private store. Default: %LOCALAPPDATA%\WorkerMarketplace\files (outside the repository).</summary>
    public string? LocalRoot { get; set; }

    /// <summary><c>DevSignature</c> (development stand-in that detects the EICAR test file) or <c>None</c> (files stay Pending).</summary>
    public string Scanner { get; set; } = "None";

    [Range(1, 60)] public int PrivateLinkMinutes { get; set; } = 5;
    [Range(1, 168)] public int PublicLinkHours { get; set; } = 24;
    [Range(1, 168)] public int UnattachedUploadHours { get; set; } = 24;

    public const long MaxImageBytes = 8 * 1024 * 1024;
    public const long MaxPdfBytes = 10 * 1024 * 1024;
}
