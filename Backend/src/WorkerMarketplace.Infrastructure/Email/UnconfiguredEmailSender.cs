using WorkerMarketplace.Application.Abstractions;

namespace WorkerMarketplace.Infrastructure.Email;

/// <summary>No email service configured: every send fails.</summary>
internal sealed class UnconfiguredEmailSender : IEmailSender
{
    public Task SendAsync(string toAddress, string subject, string body, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("No email service is configured.");

    public bool IsConfigured => false;
}
