using System.Collections.Concurrent;
using WorkerMarketplace.Application.Abstractions;

namespace WorkerMarketplace.Tests.Identity;

/// <summary>Keeps every WhatsApp code and message instead of sending it.</summary>
public sealed class CapturingWhatsApp : IWhatsAppSender
{
    private readonly ConcurrentQueue<(string Phone, string Code)> _codes = new();
    private readonly ConcurrentQueue<(string Phone, WhatsAppMessage Message)> _updates = new();

    public bool IsConfigured { get; set; } = true;

    /// <summary>What the next sends throw, one each, as Meta being down or refusing a number would.</summary>
    public Queue<Exception> Failures { get; } = new();

    public IReadOnlyList<(string Phone, string Code)> Codes => [.. _codes];

    public IReadOnlyList<(string Phone, WhatsAppMessage Message)> Updates => [.. _updates];

    public Task SendCodeAsync(string phoneNumberE164, string code, int expiryMinutes, CancellationToken cancellationToken)
    {
        ThrowNext();
        _codes.Enqueue((phoneNumberE164, code));
        return Task.CompletedTask;
    }

    public Task SendUpdateAsync(string phoneNumberE164, WhatsAppMessage message, CancellationToken cancellationToken)
    {
        ThrowNext();
        _updates.Enqueue((phoneNumberE164, message));
        return Task.CompletedTask;
    }

    public string LastCodeFor(string phone10Digits) => _codes.Last(c => c.Phone == "+977" + phone10Digits).Code;

    private void ThrowNext()
    {
        if (Failures.TryDequeue(out var failure))
        {
            throw failure;
        }
    }
}
