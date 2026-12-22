namespace WorkerMarketplace.Application.Abstractions;

/// <summary>Sends push notifications to phones (Expo's push service, D-086).</summary>
public interface IPushSender
{
    /// <summary>
    /// Sends one message to each push address. <paramref name="data"/> travels with the message so a tap can open the
    /// right screen (for example <c>{"url": "workermarketplace://booking/…"}</c>).
    /// </summary>
    Task<PushResult> SendAsync(IReadOnlyList<string> tokens, string title, string body,
        IReadOnlyDictionary<string, string> data, CancellationToken cancellationToken);
}

/// <summary>What happened: how many were accepted, and the addresses the push service says no longer exist.</summary>
public sealed record PushResult(int Accepted, IReadOnlyList<string> Gone, IReadOnlyList<string> Errors);
