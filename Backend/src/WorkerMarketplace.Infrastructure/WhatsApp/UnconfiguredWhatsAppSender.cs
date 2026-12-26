using WorkerMarketplace.Application.Abstractions;

namespace WorkerMarketplace.Infrastructure.WhatsApp;

/// <summary>WhatsApp not set up: codes fail, so send-otp answers 503 SERVICE_UNAVAILABLE.</summary>
internal sealed class UnconfiguredWhatsAppSender : IWhatsAppSender
{
    public bool IsConfigured => false;

    public Task SendCodeAsync(string phoneNumberE164, string code, int expiryMinutes, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("WhatsApp is not configured.");

    public Task SendUpdateAsync(string phoneNumberE164, WhatsAppMessage message, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("WhatsApp is not configured.");
}
