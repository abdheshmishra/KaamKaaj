using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using WorkerMarketplace.Application.Abstractions;

namespace WorkerMarketplace.Tests.Identity;

/// <summary>Keeps every text message instead of sending it, so tests can read the codes.</summary>
public sealed partial class CapturingSms : ISmsSender
{
    private readonly ConcurrentQueue<(string Phone, string Message)> _messages = new();

    public IEnumerable<string> AllText => _messages.Select(m => m.Message);

    /// <summary>Every message so far, oldest first.</summary>
    public IReadOnlyList<(string Phone, string Message)> All => [.. _messages];

    /// <summary>The next this many sends fail, as a gateway that is down would.</summary>
    public int FailNext { get; set; }

    public Task SendAsync(string phoneNumberE164, string message, CancellationToken cancellationToken)
    {
        if (FailNext > 0)
        {
            FailNext--;
            throw new HttpRequestException("SMS gateway down (test)");
        }

        _messages.Enqueue((phoneNumberE164, message));
        return Task.CompletedTask;
    }

    public string LastCodeFor(string phone10Digits)
    {
        var lastMessage = _messages.Last(m => m.Phone == "+977" + phone10Digits).Message;
        return CodePattern().Match(lastMessage).Value;
    }

    /// <summary>The token from the last company invitation link sent to this number.</summary>
    public string LastInvitationTokenFor(string phoneE164)
    {
        var lastMessage = _messages.Last(m => m.Phone == phoneE164).Message;
        return InvitationTokenPattern().Match(lastMessage).Value;
    }

    [GeneratedRegex("[0-9]{6}")]
    private static partial Regex CodePattern();

    [GeneratedRegex("inv_[A-Za-z0-9_-]+")]
    private static partial Regex InvitationTokenPattern();
}
