using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using WorkerMarketplace.Application.Abstractions;

namespace WorkerMarketplace.Tests.Identity;

/// <summary>Keeps every email instead of sending it, so tests can read the staff links.</summary>
public sealed partial class CapturingEmail : IEmailSender
{
    private readonly ConcurrentQueue<(string To, string Subject, string Body)> _messages = new();

    public IReadOnlyList<(string To, string Subject, string Body)> All => [.. _messages];

    public Task SendAsync(string toAddress, string subject, string body, CancellationToken cancellationToken)
    {
        _messages.Enqueue((toAddress, subject, body));
        return Task.CompletedTask;
    }

    /// <summary>The token from the last set-up or reset link sent to this address.</summary>
    public string LastLinkTokenFor(string email) =>
        LinkPattern().Match(_messages.Last(m => m.To == email).Body).Groups[1].Value;

    [GeneratedRegex("/password/([A-Za-z0-9_-]+)")]
    private static partial Regex LinkPattern();
}
