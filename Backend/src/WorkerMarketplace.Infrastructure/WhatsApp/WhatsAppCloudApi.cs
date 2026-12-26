using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Notifications;

namespace WorkerMarketplace.Infrastructure.WhatsApp;

/// <summary>
/// Meta's WhatsApp Cloud API: sends the approved templates, and creates them once per business account. "Accepted"
/// means Meta took the message; a number without WhatsApp can still fail afterwards (reported by webhook, KI-060).
/// </summary>
public sealed partial class WhatsAppCloudApi(HttpClient http, IOptions<WhatsAppOptions> options) : IWhatsAppSender
{
    /// <summary>131026: the number can't receive it (no WhatsApp). 131030: not on the test number's list.</summary>
    private static readonly int[] NeverDelivered = [131026, 131030];

    public bool IsConfigured => true;

    public Task SendCodeAsync(string phoneNumberE164, string code, int expiryMinutes, CancellationToken cancellationToken) =>
        // The code goes in twice: in the text and behind the "Copy code" button, which Meta stores as a url button.
        SendAsync(phoneNumberE164, WhatsAppTemplates.CodeTemplateName,
        [
            new { type = "body", parameters = Texts([code]) },
            new { type = "button", sub_type = "url", index = "0", parameters = Texts([code]) },
        ], cancellationToken);

    public Task SendUpdateAsync(string phoneNumberE164, WhatsAppMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        return SendAsync(phoneNumberE164, message.Template, [new { type = "body", parameters = Texts(message.Values) }],
            cancellationToken);
    }

    /// <summary>Sends every template to Meta for approval. One line per template: created, or why not.</summary>
    public async Task<IReadOnlyList<(string Name, bool Ok, string Result)>> CreateTemplatesAsync(int codeExpiryMinutes,
        CancellationToken cancellationToken)
    {
        var language = options.Value.TemplateLanguage;
        var all = new List<(string Name, object Body)>
        {
            (WhatsAppTemplates.CodeTemplateName, new
            {
                name = WhatsAppTemplates.CodeTemplateName,
                language,
                category = "authentication",
                components = new object[]
                {
                    new { type = "body", add_security_recommendation = true },
                    new { type = "footer", code_expiration_minutes = codeExpiryMinutes },
                    new { type = "buttons", buttons = new[] { new { type = "otp", otp_type = "copy_code" } } },
                },
            }),
        };
        all.AddRange(WhatsAppTemplates.Updates.Select(t => (t.Name, (object)new
        {
            name = t.Name,
            language,
            category = "utility",
            components = new object[] { new { type = "body", text = t.Body, example = new { body_text = new[] { t.Samples } } } },
        })));

        var results = new List<(string, bool, string)>();
        foreach (var (name, body) in all)
        {
            using var response = await PostAsync($"{options.Value.BusinessAccountId}/message_templates", body, cancellationToken)
                .ConfigureAwait(false);
            using var reply = await ReadAsync(response, cancellationToken).ConfigureAwait(false);
            results.Add(response.IsSuccessStatusCode
                ? (name, true, Text(reply, "status") ?? "sent")
                : (name, false, ErrorOf(reply, (int)response.StatusCode).Text));
        }

        return results;
    }

    /// <summary>What Meta says about our templates: name, status (APPROVED, PENDING, REJECTED) and category.</summary>
    public async Task<IReadOnlyList<string>> TemplateStatusAsync(CancellationToken cancellationToken)
    {
        using var request = Request(HttpMethod.Get,
            $"{options.Value.BusinessAccountId}/message_templates?fields=name,status,category&limit=100");
        using var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        using var reply = await ReadAsync(response, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(ErrorOf(reply, (int)response.StatusCode).Text);
        }

        return [.. reply!.RootElement.GetProperty("data").EnumerateArray()
            .Select(t => $"{t.GetProperty("name").GetString()}: {t.GetProperty("status").GetString()} ({t.GetProperty("category").GetString()})")
            .Where(line => line.StartsWith("wm_", StringComparison.Ordinal))];
    }

    /// <summary>
    /// Connects our own number to the Cloud API. Meta's website can add and verify a number but not do this step. The PIN
    /// becomes the number's two-step code, or must be the one it already has.
    /// </summary>
    public async Task RegisterNumberAsync(string pin, CancellationToken cancellationToken)
    {
        using var response = await PostAsync($"{options.Value.PhoneNumberId}/register",
            new { messaging_product = "whatsapp", pin }, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            using var reply = await ReadAsync(response, cancellationToken).ConfigureAwait(false);
            throw new HttpRequestException(ErrorOf(reply, (int)response.StatusCode).Text);
        }
    }

    /// <summary>What Meta says about the number we send from: the number, the company name, and their states.</summary>
    public async Task<IReadOnlyList<string>> NumberStatusAsync(CancellationToken cancellationToken)
    {
        string[] fields = ["display_phone_number", "verified_name", "name_status", "code_verification_status", "status"];
        using var request = Request(HttpMethod.Get, $"{options.Value.PhoneNumberId}?fields={string.Join(',', fields)}");
        using var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        using var reply = await ReadAsync(response, cancellationToken).ConfigureAwait(false);
        return response.IsSuccessStatusCode
            ? [.. fields.Select(field => $"{field}: {Text(reply, field) ?? "-"}")]
            : throw new HttpRequestException(ErrorOf(reply, (int)response.StatusCode).Text);
    }

    private async Task SendAsync(string phone, string template, object[] components, CancellationToken ct)
    {
        using var response = await PostAsync($"{options.Value.PhoneNumberId}/messages", new
        {
            messaging_product = "whatsapp",
            recipient_type = "individual",
            to = phone.TrimStart('+'),
            type = "template",
            template = new { name = template, language = new { code = options.Value.TemplateLanguage }, components },
        }, ct).ConfigureAwait(false);
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        using var reply = await ReadAsync(response, ct).ConfigureAwait(false);
        var (code, text) = ErrorOf(reply, (int)response.StatusCode);
        throw NeverDelivered.Contains(code) ? new WhatsAppUndeliverableException(text) : new HttpRequestException(text);
    }

    private async Task<HttpResponseMessage> PostAsync(string path, object body, CancellationToken ct)
    {
        using var request = Request(HttpMethod.Post, path);
        request.Content = JsonContent.Create(body);
        return await http.SendAsync(request, ct).ConfigureAwait(false);
    }

    private HttpRequestMessage Request(HttpMethod method, string path)
    {
        var settings = options.Value;
        var request = new HttpRequestMessage(method, $"{settings.GraphUrl.TrimEnd('/')}/{settings.GraphVersion}/{path}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.AccessToken);
        return request;
    }

    private static object[] Texts(IEnumerable<string> values) => [.. values.Select(v => new { type = "text", text = v })];

    /// <summary>The reply as JSON, or null when it is something else (a proxy's error page).</summary>
    private static async Task<JsonDocument?> ReadAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            return JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? Text(JsonDocument? reply, string name) =>
        reply is not null && reply.RootElement.TryGetProperty(name, out var value) ? value.GetString() : null;

    /// <summary>Meta's error number and text, without anything that looks like a phone number (it is stored and logged).</summary>
    private static (int Code, string Text) ErrorOf(JsonDocument? reply, int httpStatus)
    {
        if (reply is null || !reply.RootElement.TryGetProperty("error", out var error))
        {
            return (0, $"WhatsApp answered HTTP {httpStatus}");
        }

        var code = error.TryGetProperty("code", out var c) && c.TryGetInt32(out var number) ? number : 0;
        var message = error.TryGetProperty("message", out var m) ? m.GetString() ?? "" : "";
        var details = error.TryGetProperty("error_user_msg", out var u) ? " " + u.GetString() : "";
        return (code, $"WhatsApp error {code} (HTTP {httpStatus}): " + LongNumber().Replace(message + details, "…"));
    }

    [GeneratedRegex(@"\+?\d{8,}")]
    private static partial Regex LongNumber();
}
