using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using WorkerMarketplace.Application.Abstractions;
using WorkerMarketplace.Application.Notifications;
using WorkerMarketplace.Infrastructure.WhatsApp;

namespace WorkerMarketplace.Tests.Unit;

/// <summary>What we send to Meta's WhatsApp Cloud API and how its answers are read (D-131). No network.</summary>
public sealed partial class WhatsAppCloudApiTests
{
    [Fact]
    public async Task A_code_goes_in_the_text_and_behind_the_copy_button()
    {
        var meta = new FakeMeta("""{"messages":[{"id":"wamid.1"}]}""");

        await Api(meta).SendCodeAsync("+9779800000101", "482913", 5, default);

        var (url, token, body) = Assert.Single(meta.Requests);
        Assert.Equal("https://graph.facebook.com/v27.0/1001/messages", url);
        Assert.Equal("Bearer secret-token", token);
        Assert.Equal("whatsapp", body.GetProperty("messaging_product").GetString());
        Assert.Equal("9779800000101", body.GetProperty("to").GetString());
        var template = body.GetProperty("template");
        Assert.Equal("wm_sign_in_code", template.GetProperty("name").GetString());
        Assert.Equal("en", template.GetProperty("language").GetProperty("code").GetString());
        var parts = template.GetProperty("components").EnumerateArray().ToList();
        Assert.Equal(["body", "button"], parts.Select(p => p.GetProperty("type").GetString()));
        Assert.Equal("url", parts[1].GetProperty("sub_type").GetString());
        Assert.Equal("0", parts[1].GetProperty("index").GetString());
        Assert.All(parts, p => Assert.Equal("482913", p.GetProperty("parameters")[0].GetProperty("text").GetString()));
    }

    [Fact]
    public async Task A_number_that_can_never_get_it_is_told_apart_and_no_phone_number_ends_up_in_the_error()
    {
        const string refused = """{"error":{"code":131030,"message":"(#131030) 9779800000101 not in allowed list"}}""";
        const string busy = """{"error":{"code":131056,"message":"Too many messages"}}""";
        var message = new WhatsAppMessage("t", ["a"], "a");

        var never = await Assert.ThrowsAsync<WhatsAppUndeliverableException>(() =>
            Api(new FakeMeta(refused, HttpStatusCode.BadRequest)).SendUpdateAsync("+9779800000101", message, default));
        Assert.DoesNotContain("98000", never.Message);
        Assert.Contains("131030", never.Message);
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            Api(new FakeMeta(busy, HttpStatusCode.BadRequest)).SendUpdateAsync("+9779800000101", message, default));
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            Api(new FakeMeta("<html>bad gateway</html>", HttpStatusCode.BadGateway)).SendUpdateAsync("+9779800000101", message, default));
    }

    [Fact]
    public async Task Creating_templates_sends_the_code_template_and_all_nine_texts()
    {
        var meta = new FakeMeta("""{"id":"1","status":"PENDING"}""");

        var results = await Api(meta).CreateTemplatesAsync(5, default);

        Assert.Equal(10, results.Count);
        Assert.All(results, r => Assert.True(r.Ok));
        Assert.All(meta.Requests, r => Assert.EndsWith("/2002/message_templates", r.Url));
        Assert.Equal("authentication", meta.Requests[0].Body.GetProperty("category").GetString());
        Assert.All(meta.Requests.Skip(1), r => Assert.Equal("utility", r.Body.GetProperty("category").GetString()));
    }

    [Fact]
    public async Task Our_own_number_is_registered_with_the_pin_and_its_name_can_be_read()
    {
        var meta = new FakeMeta("""{"success":true}""");
        await Api(meta).RegisterNumberAsync("482913", default);
        var (url, _, body) = Assert.Single(meta.Requests);
        Assert.EndsWith("/1001/register", url);
        Assert.Equal("482913", body.GetProperty("pin").GetString());

        var lines = await Api(new FakeMeta("""{"verified_name":"KaamKaaj","name_status":"APPROVED"}""")).NumberStatusAsync(default);
        Assert.Contains("verified_name: KaamKaaj", lines);
        Assert.Contains("status: -", lines);
        await Assert.ThrowsAsync<HttpRequestException>(() => Api(new FakeMeta(
            """{"error":{"code":133005,"message":"Two step verification PIN Mismatch"}}""", HttpStatusCode.BadRequest))
            .RegisterNumberAsync("482913", default));
    }

    [Fact]
    public void Every_text_follows_Metas_rules()
    {
        Assert.Equal(9, WhatsAppTemplates.Updates.Select(t => t.Name).Distinct().Count());
        foreach (var template in WhatsAppTemplates.Updates)
        {
            Assert.Matches("^[a-z0-9_]+$", template.Name);
            Assert.DoesNotMatch(@"^\{\{|\}\}$", template.Body); // no gap at the start or end
            Assert.Equal(["1", "2", "3", "4", "5"], Gap().Matches(template.Body).Select(m => m.Groups[1].Value).Order());
            Assert.DoesNotContain("{{", template.Fill(template.Samples));
            Assert.InRange(template.Body.Length, 1, 1024);
        }
    }

    [Fact]
    public void Values_are_never_empty_or_broken_over_lines_and_times_are_Nepal_time()
    {
        Assert.Equal("Tap repair", WhatsAppUpdates.Clean(" Tap \n  repair ", "-"));
        Assert.Equal("the customer", WhatsAppUpdates.Clean("  ", "the customer"));
        Assert.Equal("Fri 1 Jan 2027, 12:15 AM",
            WhatsAppUpdates.NepalTimeText(new DateTime(2026, 12, 31, 18, 30, 0, DateTimeKind.Utc)));
    }

    private static WhatsAppCloudApi Api(FakeMeta meta) => new(new HttpClient(meta), Options.Create(new WhatsAppOptions
    {
        Provider = "CloudApi", PhoneNumberId = "1001", BusinessAccountId = "2002", AccessToken = "secret-token",
    }));

    [GeneratedRegex(@"\{\{(\d)\}\}")]
    private static partial Regex Gap();

    private sealed class FakeMeta(string reply, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        public List<(string Url, string? Token, JsonElement Body)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null
                ? default
                : JsonDocument.Parse(await request.Content.ReadAsStringAsync(cancellationToken)).RootElement;
            Requests.Add((request.RequestUri!.ToString(), request.Headers.Authorization?.ToString(), body));
            return new HttpResponseMessage(status) { Content = new StringContent(reply) };
        }
    }
}
