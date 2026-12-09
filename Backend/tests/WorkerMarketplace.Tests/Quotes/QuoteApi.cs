using WorkerMarketplace.Tests.Bookings;
using WorkerMarketplace.Tests.Discovery;
using static WorkerMarketplace.Tests.Bookings.BookingApi;

namespace WorkerMarketplace.Tests.Quotes;

/// <summary>Request-for-quotes URLs and bodies used by the quote tests.</summary>
public static class QuoteApi
{
    public const string JobRequestsUrl = "/api/v1/job-requests";

    public static string JobRequest(string id) => $"{JobRequestsUrl}/{id}";

    public static string ProviderView(string id) => $"/api/v1/provider/job-requests/{id}";

    public static string Versions(string quoteId) => $"/api/v1/quotes/{quoteId}/versions";

    /// <summary>The customer's preferred dates: tomorrow 08:00 to the day after at 18:00 (Kathmandu).</summary>
    public static object Request(BookingTestWorld world, TestCustomer customer) => new
    {
        serviceId = world.Data.FixedService,
        description = "Two bedroom walls have damp patches; repaint needed.",
        addressId = customer.AddressId,
        preferredFromUtc = SearchTestWorld.Iso(SlotOn(world, 1, "08:00")),
        preferredToUtc = SearchTestWorld.Iso(SlotOn(world, 2, "18:00")),
        preferredTimeOfDay = "Morning",
        budgetMax = 15000,
    };

    /// <summary>Two walls of labour and four litres of primer, with a 300 discount: total 4500.</summary>
    public static object Quote(DateTime start, decimal discount = 300, string? validUntilUtc = null) => new
    {
        items = new object[]
        {
            new { itemType = "Labour", description = "Damp treatment, 2 walls", quantity = 2, unit = "wall",
                unitPrice = 1500 },
            new { itemType = "Materials", description = "Waterproof primer", quantity = 4, unit = "litre",
                unitPrice = 450 },
        },
        discount,
        estimatedDuration = "2 days",
        validUntilUtc,
        termsText = "Customer provides ladder access.",
        proposedSlotStartUtc = SearchTestWorld.Iso(start),
        proposedSlotEndUtc = SearchTestWorld.Iso(start.AddHours(2)),
    };

    public static DateTime SlotOn(BookingTestWorld world, int daysAhead, string localTime) =>
        SearchTestWorld.NepalTimeToUtc(world.Providers.NepalToday().AddDays(daysAhead), localTime);

    /// <summary>Sends the request and returns its public id.</summary>
    public static async Task<string> AskForQuotesAsync(this HttpClient client, BookingTestWorld world,
        TestCustomer customer)
    {
        var body = await Json(await client.Post(customer.Account, JobRequestsUrl, Request(world, customer)));
        return body.TryGetProperty("publicId", out var id)
            ? id.GetString()!
            : throw new InvalidOperationException("Request failed: " + body);
    }

    /// <summary>Sends a first quote and returns the quote's id.</summary>
    public static async Task<string> QuoteAsync(this HttpClient client, TestProvider provider, string requestId,
        object quote)
    {
        var body = await Json(await client.Post(provider.Account, JobRequest(requestId) + "/quotes", quote));
        return body.TryGetProperty("quoteId", out var id)
            ? id.GetString()!
            : throw new InvalidOperationException("Quote failed: " + body);
    }
}
