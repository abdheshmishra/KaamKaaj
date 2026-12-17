using System.ComponentModel.DataAnnotations;

namespace WorkerMarketplace.Application.Identity;

/// <summary>Access and refresh token settings. Configuration section "Auth".</summary>
public sealed class AuthOptions
{
    public const string Section = "Auth";

    [Required]
    public string Issuer { get; set; } = "WorkerMarketplace";

    [Required]
    public string Audience { get; set; } = "WorkerMarketplace.Apps";

    /// <summary>
    /// Secret key for signing access tokens (HMAC-SHA256). User-secrets / environment only; at least 32 characters.
    /// </summary>
    [Required]
    [MinLength(32)]
    public string SigningKey { get; set; } = "";

    [Range(1, 60)]
    public int AccessTokenMinutes { get; set; } = 15;

    [Range(1, 90)]
    public int RefreshTokenDays { get; set; } = 30;

    /// <summary>
    /// How long a just-replaced refresh token may still be swapped once more (D-074). Covers a reply that never
    /// reached the browser (page reloaded or closed mid-refresh) and two tabs refreshing at once. After this, using
    /// it again counts as reuse and ends the session. 0 turns the grace period off.
    /// </summary>
    [Range(0, 60)]
    public int RefreshReuseGraceSeconds { get; set; } = 30;
}
