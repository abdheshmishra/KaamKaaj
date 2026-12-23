using System.ComponentModel.DataAnnotations;

namespace WorkerMarketplace.Application.Identity;

/// <summary>Staff sign-in settings. Configuration section "Staff".</summary>
public sealed class StaffOptions
{
    public const string Section = "Staff";

    public const int PasswordMaxLength = 256;

    /// <summary>The admin website, for the set-up and reset links in staff emails (D-114).</summary>
    public string AdminSiteUrl { get; set; } = "http://localhost:5174";

    [Range(3, 20)]
    public int LockoutFailures { get; set; } = 5;

    [Range(1, 1440)]
    public int LockoutMinutes { get; set; } = 15;

    [Range(12, 128)]
    public int PasswordMinLength { get; set; } = 12;

    [Range(1, 168)]
    public int PasswordLinkHours { get; set; } = 24;

    /// <summary>Staff sessions end this long after sign-in; refreshing does not extend them.</summary>
    [Range(1, 24)]
    public int SessionHours { get; set; } = 12;

    /// <summary>How long the step-1 challenge (password checked, waiting for the code) stays valid.</summary>
    [Range(1, 30)]
    public int ChallengeMinutes { get; set; } = 5;
}
