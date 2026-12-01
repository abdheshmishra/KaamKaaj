using System.ComponentModel.DataAnnotations;

namespace WorkerMarketplace.Application.Files;

/// <summary>File upload and link settings. Configuration section "Files".</summary>
public sealed class FilesOptions
{
    public const string Section = "Files";

    public const long MaxImageBytes = 8 * 1024 * 1024;
    public const long MaxPdfBytes = 10 * 1024 * 1024;

    /// <summary>
    /// Secret key that signs file links (HMAC-SHA256). User-secrets / environment only; at least 32 characters.
    /// </summary>
    [Required]
    [MinLength(32)]
    public string LinkSigningKey { get; set; } = "";

    /// <summary>
    /// Folder for the local private store. Default: %LOCALAPPDATA%\WorkerMarketplace\files (outside the repository).
    /// </summary>
    public string? LocalRoot { get; set; }

    /// <summary>
    /// <c>DevSignature</c> (development stand-in that detects the EICAR test file) or <c>None</c> (files stay Pending).
    /// </summary>
    public string Scanner { get; set; } = "None";

    [Range(1, 60)]
    public int PrivateLinkMinutes { get; set; } = 5;

    [Range(1, 168)]
    public int PublicLinkHours { get; set; } = 24;

    [Range(1, 168)]
    public int UnattachedUploadHours { get; set; } = 24;
}
