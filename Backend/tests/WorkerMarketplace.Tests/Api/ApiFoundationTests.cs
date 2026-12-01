using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using WorkerMarketplace.API.Foundation;

namespace WorkerMarketplace.Tests.Api;

/// <summary>Checks behaviour shared by every endpoint (errors, headers, health checks) on the running app.</summary>
public sealed class ApiFoundationTests(TestApiFactory factory) : IClassFixture<TestApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Live_health_check_is_healthy_without_a_database()
    {
        var response = await _client.GetAsync(new Uri(ApiRoutes.HealthLive, UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = await ReadJson(response);
        Assert.Equal("Healthy", body.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Ready_health_check_reports_database_down_without_details()
    {
        var response = await _client.GetAsync(new Uri(ApiRoutes.HealthReady, UriKind.Relative));
        var text = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        using var body = JsonDocument.Parse(text);
        var checks = body.RootElement.GetProperty("checks");
        Assert.Equal("Unhealthy", body.RootElement.GetProperty("status").GetString());
        Assert.Equal("Unhealthy", checks.GetProperty("database").GetString());
        Assert.DoesNotContain("127.0.0.1", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Password", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Unknown_route_returns_problem_details_with_code_and_trace_id()
    {
        var response = await _client.GetAsync(new Uri("/api/v1/does-not-exist", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var body = await ReadJson(response);
        var problem = body.RootElement;
        Assert.Equal("NOT_FOUND", problem.GetProperty("code").GetString());
        Assert.Equal("https://errors.workermarketplace.example/NOT_FOUND", problem.GetProperty("type").GetString());
        Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task Unexpected_exception_returns_500_without_leaking_details()
    {
        var response = await _client.GetAsync(new Uri("/api/v1/test-only/crash", UriKind.Relative));
        var text = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.DoesNotContain("secret-host", text, StringComparison.Ordinal);
        Assert.DoesNotContain("do-not-leak", text, StringComparison.Ordinal);
        Assert.DoesNotContain("InvalidOperationException", text, StringComparison.Ordinal);
        Assert.DoesNotContain("   at ", text, StringComparison.Ordinal); // no stack trace
        using var body = JsonDocument.Parse(text);
        Assert.Equal("INTERNAL_ERROR", body.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Business_error_keeps_its_code_status_and_message()
    {
        var response = await _client.GetAsync(new Uri("/api/v1/test-only/slot-taken", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var body = await ReadJson(response);
        Assert.Equal("SLOT_TAKEN", body.RootElement.GetProperty("code").GetString());
        Assert.Equal("This time slot is no longer available.", body.RootElement.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Not_yours_looks_the_same_as_not_found()
    {
        var response = await _client.GetAsync(new Uri("/api/v1/test-only/not-yours", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        using var body = await ReadJson(response);
        Assert.Equal("NOT_FOUND", body.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Valid_body_is_accepted_and_returned_in_camel_case()
    {
        var echoUrl = new Uri("/api/v1/test-only/echo", UriKind.Relative);

        var response = await _client.PostAsJsonAsync(echoUrl, new { name = "Hari", quantity = 2 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = await ReadJson(response);
        Assert.Equal("Hari", body.RootElement.GetProperty("name").GetString());
        Assert.Equal(2, body.RootElement.GetProperty("quantity").GetInt32());
    }

    [Fact]
    public async Task Unknown_json_property_is_rejected_as_bad_request()
    {
        // For example a client trying to send its own total: the server must never accept fields it did not ask for.
        var echoUrl = new Uri("/api/v1/test-only/echo", UriKind.Relative);

        var response = await _client.PostAsJsonAsync(echoUrl, new { name = "Hari", quantity = 2, total = 1 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var body = await ReadJson(response);
        Assert.Equal("BAD_REQUEST", body.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Malformed_json_is_rejected_as_bad_request()
    {
        using var content = new StringContent("{ not json", Encoding.UTF8, "application/json");

        var response = await _client.PostAsync(new Uri("/api/v1/test-only/echo", UriKind.Relative), content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var body = await ReadJson(response);
        Assert.Equal("BAD_REQUEST", body.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Unsupported_api_version_is_not_served()
    {
        var response = await _client.GetAsync(new Uri("/api/v2/test-only/not-yours", UriKind.Relative));

        Assert.True(response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.NotFound,
            $"Unexpected status {response.StatusCode}");
    }

    [Fact]
    public async Task Safe_correlation_id_is_echoed_back()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, ApiRoutes.HealthLive);
        request.Headers.Add(CorrelationIdMiddleware.HeaderName, "app-1234_abc.5");

        var response = await _client.SendAsync(request);

        Assert.Equal("app-1234_abc.5", response.Headers.GetValues(CorrelationIdMiddleware.HeaderName).Single());
    }

    [Fact]
    public async Task Unsafe_correlation_id_is_replaced()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, ApiRoutes.HealthLive);
        request.Headers.TryAddWithoutValidation(CorrelationIdMiddleware.HeaderName, "bad id\" injected");

        var response = await _client.SendAsync(request);

        var returned = response.Headers.GetValues(CorrelationIdMiddleware.HeaderName).Single();
        Assert.NotEqual("bad id\" injected", returned);
        Assert.Matches("^[A-Za-z0-9._-]+$", returned);
    }

    [Fact]
    public async Task Security_headers_are_set()
    {
        var response = await _client.GetAsync(new Uri(ApiRoutes.HealthLive, UriKind.Relative));

        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
    }

    [Fact]
    public async Task Swagger_document_is_available_in_development()
    {
        var response = await _client.GetAsync(new Uri("/swagger/v1/swagger.json", UriKind.Relative));
        var text = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("/api/v1/test-only/echo", text, StringComparison.Ordinal);
    }

    private static async Task<JsonDocument> ReadJson(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync());
}
