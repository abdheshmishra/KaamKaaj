namespace WorkerMarketplace.Infrastructure.Email;

/// <summary>Email settings, read from the "Email" section. No email service has been chosen yet.</summary>
public sealed class EmailOptions
{
    public const string Section = "Email";

    /// <summary><c>DevFile</c> (development only) or <c>None</c> (no email can be sent).</summary>
    public string Provider { get; set; } = "None";

    /// <summary>Where DevFile writes emails. Default: %TEMP%\WorkerMarketplace\dev-email.txt (outside the repository).</summary>
    public string? DevFilePath { get; set; }
}
