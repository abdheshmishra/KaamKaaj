using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;

namespace WorkerMarketplace.Infrastructure.Push;

/// <summary>
/// Sends through Expo's push service, which passes the message on to Google (Android) or Apple (iPhone). Messages go
/// in batches of 100, as Expo asks. A "DeviceNotRegistered" answer means the app was removed from that phone.
/// </summary>
internal sealed partial class ExpoPushSender(HttpClient http, IOptions<PushOptions> options, ILogger<ExpoPushSender> logger)
    : IPushSender
{
    private const int BatchSize = 100;

    public async Task<PushResult> SendAsync(IReadOnlyList<string> tokens, string title, string body,
        IReadOnlyDictionary<string, string> data, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        var accepted = 0;
        var gone = new List<string>();
        var errors = new List<string>();
        foreach (var batch in tokens.Chunk(BatchSize))
        {
            var messages = batch.Select(t => new ExpoMessage(t, title, body, data, "default", "high")).ToList();
            using var request = new HttpRequestMessage(HttpMethod.Post, options.Value.ExpoUrl)
            {
                Content = JsonContent.Create(messages, options: Json),
            };
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            if (options.Value.ExpoAccessToken is { Length: > 0 } accessToken)
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            }

            using var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                LogRefused(logger, (int)response.StatusCode);
                errors.Add($"HTTP {(int)response.StatusCode}");
                continue;
            }

            var reply = await response.Content.ReadFromJsonAsync<ExpoReply>(Json, cancellationToken)
                .ConfigureAwait(false);
            var tickets = reply?.Data ?? [];
            for (var i = 0; i < tickets.Count && i < batch.Length; i++)
            {
                if (tickets[i].Status == "ok")
                {
                    accepted++;
                }
                else if (tickets[i].Details?.Error == "DeviceNotRegistered")
                {
                    gone.Add(batch[i]);
                }
                else
                {
                    errors.Add(tickets[i].Details?.Error ?? tickets[i].Message ?? "error");
                }
            }
        }

        return new PushResult(accepted, gone, errors);
    }

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    [LoggerMessage(Level = LogLevel.Warning, Message = "Expo push service refused the request: HTTP {Status}")]
    private static partial void LogRefused(ILogger logger, int status);

    private sealed record ExpoMessage(string To, string Title, string Body,
        IReadOnlyDictionary<string, string> Data, string Sound, string Priority);

    private sealed record ExpoReply(IReadOnlyList<ExpoTicket>? Data);

    private sealed record ExpoTicket(string? Status, string? Message, ExpoDetails? Details);

    private sealed record ExpoDetails(string? Error);
}
