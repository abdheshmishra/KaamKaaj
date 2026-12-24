using System.Net;
using System.Text.Json;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Discovery;
using WorkerMarketplace.Tests.Identity;
using static WorkerMarketplace.Tests.Bookings.BookingApi;

namespace WorkerMarketplace.Tests.Bookings;

/// <summary>
/// With the 30-second reuse of who offers a service turned on, as on a real server (D-127): bookings are still read
/// fresh, and a booking request always checks the provider again. Real SQL Server, rolled back.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class BrowseReuseTests : IDisposable
{
    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public BrowseReuseTests()
    {
        _factory = new AuthApiFactory(DatabaseFactAttribute.ConnectionString ?? "Data Source=(none)");
        _factory.Settings["Discovery:BrowseCacheSeconds"] = "30";
        _client = _factory.CreateHttpsClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [DatabaseFact]
    public async Task A_booked_time_disappears_from_search_at_once_and_a_booking_rechecks_the_provider()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var first = await world.CustomerAsync();
        var second = await world.CustomerAsync("Gita Rai");
        var booked = await world.WorkerAsync();
        var offDuty = await world.WorkerAsync();
        var slot = await world.TomorrowAsync();
        var search = $"/api/v1/providers/search?serviceId={world.Data.FixedService}&wardId={world.Data.EnabledWard}"
                     + $"&slotStartUtc={SearchTestWorld.Iso(slot.Start)}&slotEndUtc={SearchTestWorld.Iso(slot.End)}";

        var before = await CountAsync(search); // fills the reuse
        var request = await _client.Post(first.Account, BookingsUrl, world.Request(first, booked, slot));
        var afterBooking = await CountAsync(search);
        await world.Providers.ChangeProviderAsync(offDuty.Provider, p => p.IsOnDuty = false);
        var refused = await _client.Post(second.Account, BookingsUrl, world.Request(second, offDuty, slot));

        Assert.Equal(2, before);
        Assert.Equal(HttpStatusCode.Created, request.StatusCode);
        Assert.Equal(1, afterBooking); // bookings are never reused
        Assert.NotEqual(HttpStatusCode.Created, refused.StatusCode); // the request checks the provider fresh
    }

    private async Task<int> CountAsync(string url)
    {
        var response = await _client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return body.RootElement.GetProperty("totalCount").GetInt32();
    }
}
