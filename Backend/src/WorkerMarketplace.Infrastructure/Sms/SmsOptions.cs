namespace WorkerMarketplace.Infrastructure.Sms;

/// <summary>SMS settings, read from the "Sms" section. The real Nepal SMS gateway has not been chosen yet.</summary>
public sealed class SmsOptions
{
    public const string Section = "Sms";

    /// <summary>
    /// <c>DevFile</c> (development and trial server only) or <c>None</c> (sending fails with 503 until a gateway is added).
    /// </summary>
    public string Provider { get; set; } = "None";

    /// <summary>
    /// Where DevFile writes messages. Default: %TEMP%\WorkerMarketplace\dev-sms.txt (outside the repository).
    /// A relative path starts at the server's own folder.
    /// </summary>
    public string? DevFilePath { get; set; }
}
