using System.Collections.Concurrent;
using WorkerMarketplace.Application.Abstractions;

namespace WorkerMarketplace.Tests.Identity;

/// <summary>Records push messages instead of sending them. Tokens in <see cref="Gone"/> answer "not registered".</summary>
public sealed class CapturingPush : IPushSender
{
    public ConcurrentQueue<(string Token, string Title, IReadOnlyDictionary<string, string> Data)> Sent { get; } = new();

    public HashSet<string> Gone { get; } = [];

    /// <summary>How many next calls fail as if Expo could not be reached.</summary>
    public int FailNext { get; set; }

    public Task<PushResult> SendAsync(IReadOnlyList<string> tokens, string title, string body,
        IReadOnlyDictionary<string, string> data, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        if (FailNext > 0)
        {
            FailNext--;
            throw new HttpRequestException("Expo could not be reached (test).");
        }

        var gone = tokens.Where(Gone.Contains).ToList();
        foreach (var token in tokens.Except(gone))
        {
            Sent.Enqueue((token, title, data));
        }

        return Task.FromResult(new PushResult(tokens.Count - gone.Count, gone, []));
    }
}
