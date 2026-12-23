using WorkerMarketplace.Application.Abstractions;

namespace WorkerMarketplace.Infrastructure.Sms;

/// <summary>No gateway configured: every send fails, so send-otp answers 503 SERVICE_UNAVAILABLE.</summary>
internal sealed class UnconfiguredSmsSender : ISmsSender
{
    public Task SendAsync(string phoneNumberE164, string message, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("No SMS gateway is configured.");

    public bool IsConfigured => false;
}
