using System.ComponentModel.DataAnnotations;

namespace WorkerMarketplace.Application.Identity;

/// <summary>One-time code settings (FR-AUTH-002/003, API_CONTRACT §13). Section "Otp".</summary>
public sealed class OtpOptions
{
    public const string Section = "Otp";

    /// <summary>Secret key for hashing codes (HMAC-SHA256). User-secrets / environment only; at least 32 characters.</summary>
    [Required, MinLength(32)]
    public string HashKey { get; set; } = "";

    [Range(60, 1800)] public int ExpirySeconds { get; set; } = 300;
    [Range(1, 10)] public int MaxAttempts { get; set; } = 5;
    [Range(10, 600)] public int ResendCooldownSeconds { get; set; } = 60;
    [Range(1, 100)] public int MaxPerPhonePerHour { get; set; } = 5;
    [Range(1, 1000)] public int MaxPerIpPerHour { get; set; } = 20;
    [Range(1, 100)] public int MaxPerDevicePerHour { get; set; } = 10;

    public const int CodeLength = 6;
}

/// <summary>Staff sign-in settings (FR-AUTH-014, T-02). Section "Staff".</summary>
public sealed class StaffOptions
{
    public const string Section = "Staff";

    [Range(3, 20)] public int LockoutFailures { get; set; } = 5;
    [Range(1, 1440)] public int LockoutMinutes { get; set; } = 15;
    [Range(12, 128)] public int PasswordMinLength { get; set; } = 12;
    [Range(1, 168)] public int PasswordLinkHours { get; set; } = 24;

    /// <summary>Staff sessions end this long after sign-in; refreshing does not extend them (API_CONTRACT §2).</summary>
    [Range(1, 24)] public int SessionHours { get; set; } = 12;

    /// <summary>How long the step-1 challenge (password checked, waiting for the code) stays valid.</summary>
    [Range(1, 30)] public int ChallengeMinutes { get; set; } = 5;

    public const int PasswordMaxLength = 256;
}

/// <summary>Token settings (API_CONTRACT §2). Section "Auth".</summary>
public sealed class AuthOptions
{
    public const string Section = "Auth";

    [Required] public string Issuer { get; set; } = "WorkerMarketplace";
    [Required] public string Audience { get; set; } = "WorkerMarketplace.Apps";

    /// <summary>Secret key for signing access tokens (HMAC-SHA256). User-secrets / environment only; at least 32 characters.</summary>
    [Required, MinLength(32)]
    public string SigningKey { get; set; } = "";

    [Range(1, 60)] public int AccessTokenMinutes { get; set; } = 15;
    [Range(1, 90)] public int RefreshTokenDays { get; set; } = 30;
}
