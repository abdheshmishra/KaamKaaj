using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Infrastructure.Sms;

namespace WorkerMarketplace.Infrastructure.WhatsApp;

/// <summary>
/// Development stand-in: writes the message, marked [WhatsApp], to the development message file (dev-sms.txt), so
/// there is one place to look for codes. Refuses to run outside Development, like the file writer it uses.
/// </summary>
internal sealed class DevFileWhatsAppSender(DevFileSmsSender file) : IWhatsAppSender
{
    public bool IsConfigured => true;

    public Task SendCodeAsync(string phoneNumberE164, string code, int expiryMinutes, CancellationToken cancellationToken) =>
        file.SendAsync(phoneNumberE164,
            $"[WhatsApp] Your Worker Marketplace code is {code}. It expires in {expiryMinutes} minutes. Never share this code.",
            cancellationToken);

    public Task SendUpdateAsync(string phoneNumberE164, WhatsAppMessage message, CancellationToken cancellationToken) =>
        file.SendAsync(phoneNumberE164, "[WhatsApp] " + message.Text, cancellationToken);
}
