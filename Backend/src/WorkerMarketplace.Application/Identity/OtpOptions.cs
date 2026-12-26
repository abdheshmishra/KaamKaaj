using System.ComponentModel.DataAnnotations;

namespace WorkerMarketplace.Application.Identity;

/// <summary>One-time code settings. Configuration section "Otp".</summary>
public sealed class OtpOptions
{
    public const string Section = "Otp";

    public const int CodeLength = 6;

    /// <summary>
    /// Secret key for hashing codes (HMAC-SHA256). User-secrets / environment only; at least 32 characters.
    /// </summary>
    [Required]
    [MinLength(32)]
    public string HashKey { get; set; } = "";

    /// <summary>How codes reach people: <c>WhatsApp</c> (D-131) or <c>Sms</c>.</summary>
    [RegularExpression("WhatsApp|Sms")]
    public string Channel { get; set; } = WhatsAppChannel;

    public const string WhatsAppChannel = "WhatsApp";

    /// <summary>
    /// The same sign-in code for everybody instead of a random one (D-134). Trial server and development only:
    /// any other server refuses to start with it, because anyone could sign in as anyone.
    /// </summary>
    [RegularExpression("[0-9]{6}")]
    public string? TestCode { get; set; }

    [Range(60, 1800)]
    public int ExpirySeconds { get; set; } = 300;

    [Range(1, 10)]
    public int MaxAttempts { get; set; } = 5;

    [Range(10, 600)]
    public int ResendCooldownSeconds { get; set; } = 60;

    [Range(1, 100)]
    public int MaxPerPhonePerHour { get; set; } = 5;

    [Range(1, 1000)]
    public int MaxPerIpPerHour { get; set; } = 20;

    [Range(1, 100)]
    public int MaxPerDevicePerHour { get; set; } = 10;
}
