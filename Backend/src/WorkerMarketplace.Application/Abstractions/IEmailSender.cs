namespace WorkerMarketplace.Application.Abstractions;

/// <summary>
/// Sends an email (staff set-up and reset links). No email service is chosen yet; development writes to a local file.
/// Implementations must never log the message body (it can contain a link token).
/// </summary>
public interface IEmailSender
{
    Task SendAsync(string toAddress, string subject, string body, CancellationToken cancellationToken);

    /// <summary>False when no email service is set up: staff links can't be sent, so creating staff is refused.</summary>
    bool IsConfigured => true;
}
