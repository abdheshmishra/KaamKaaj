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
}
