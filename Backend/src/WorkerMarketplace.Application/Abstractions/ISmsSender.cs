namespace WorkerMarketplace.Application.Abstractions;

/// <summary>
/// Sends a text message. The real Nepal SMS gateway is chosen later; development uses a local file.
/// Implementations must never log the message text (it can contain a code).
/// </summary>
public interface ISmsSender
{
    Task SendAsync(string phoneNumberE164, string message, CancellationToken cancellationToken);

    /// <summary>False when no gateway is set up: alerts by SMS are then not queued at all (D-101).</summary>
    bool IsConfigured => true;
}
