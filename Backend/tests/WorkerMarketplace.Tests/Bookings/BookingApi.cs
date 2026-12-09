using System.Net.Http.Json;
using System.Text.Json;
using WorkerMarketplace.Tests.Identity;

namespace WorkerMarketplace.Tests.Bookings;

/// <summary>Booking URLs and small helpers to call them and read the answers.</summary>
public static class BookingApi
{
    public const string BookingsUrl = "/api/v1/bookings";
    public const string Preview = BookingsUrl + "/price-preview";
    public const string ProviderJobs = "/api/v1/provider/jobs";
    public const string CompanyJobs = "/api/v1/company/jobs";

    public static string Booking(string id) => $"{BookingsUrl}/{id}";

    public static Task<HttpResponseMessage> Post(this HttpClient client, TestAccount account, string url,
        object body) =>
        client.SendAsync(account, HttpMethod.Post, url, body, idempotencyKey: true);

    public static Task<HttpResponseMessage> Get(this HttpClient client, TestAccount account, string url) =>
        client.SendAsync(account, HttpMethod.Get, url);

    /// <summary>Sends the request and returns the new booking's public id.</summary>
    public static async Task<string> BookAsync(this HttpClient client, TestCustomer customer, object request)
    {
        var response = await client.Post(customer.Account, BookingsUrl, request);
        var body = await Json(response);
        return body.TryGetProperty("publicId", out var publicId)
            ? publicId.GetString()!
            : throw new InvalidOperationException("Booking failed: " + body);
    }

    public static async Task<JsonElement> Json(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();

    public static async Task<string?> Code(HttpResponseMessage response) =>
        (await Json(response)).GetProperty("code").GetString();

    /// <summary>The first error code for one field of a 422 answer.</summary>
    public static async Task<string?> FieldCode(HttpResponseMessage response, string field) =>
        (await Json(response)).GetProperty("errors").GetProperty(field)[0].GetString();

    public static List<string?> Strings(JsonElement array) =>
        array.EnumerateArray().Select(item => item.GetString()).ToList();
}
