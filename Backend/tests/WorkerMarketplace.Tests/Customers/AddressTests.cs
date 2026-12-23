using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Core.Customers;
using WorkerMarketplace.Core.Geography;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;
using WorkerMarketplace.Tests.Providers;

namespace WorkerMarketplace.Tests.Customers;

/// <summary>
/// A customer's saved addresses: add, list, edit, default switching and delete. Real SQL Server, rolled back.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class AddressTests : IDisposable
{
    private const string Url = "/api/v1/me/addresses";

    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public AddressTests()
    {
        _factory = new AuthApiFactory(DatabaseFactAttribute.ConnectionString ?? "Data Source=(none)");
        _client = _factory.CreateHttpsClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [DatabaseFact]
    public async Task An_added_address_is_listed_with_its_area_and_pin()
    {
        var data = await ProviderTestData.CreateAsync(_factory);
        var customer = await CustomerAsync();

        var added = await Send(customer, HttpMethod.Post, Url,
            Body(data.EnabledWard, "Home", isDefault: true, latitude: 27.678912m, longitude: 85.307341m), key: true);
        var list = await Json(await Send(customer, HttpMethod.Get, Url));

        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        Assert.NotNull(added.Headers.ETag);
        var addressId = (await Json(added)).GetProperty("addressId").GetString();
        Assert.EndsWith("/api/v1/me/addresses/" + addressId, added.Headers.Location!.ToString());
        var item = Assert.Single(list.GetProperty("items").EnumerateArray());
        Assert.Equal("Home", item.GetProperty("label").GetString());
        Assert.True(item.GetProperty("hasPin").GetBoolean());
        Assert.True(item.GetProperty("isDefault").GetBoolean());
        Assert.Equal(27.678912m, item.GetProperty("latitude").GetDecimal());
        var ward = item.GetProperty("ward");
        Assert.Equal(1, ward.GetProperty("wardNo").GetInt32());
        Assert.Equal("Test Metro", ward.GetProperty("municipality").GetProperty("name").GetString());
        Assert.Equal("Test District", ward.GetProperty("district").GetProperty("name").GetString());
        Assert.True(ward.GetProperty("isEnabled").GetBoolean());
    }

    [DatabaseFact]
    public async Task A_new_default_switches_the_old_default_off()
    {
        var data = await ProviderTestData.CreateAsync(_factory);
        var customer = await CustomerAsync();
        await Send(customer, HttpMethod.Post, Url, Body(data.EnabledWard, "Home", isDefault: true), key: true);

        await Send(customer, HttpMethod.Post, Url, Body(data.SecondWard, "Office", isDefault: true), key: true);
        var items = (await Json(await Send(customer, HttpMethod.Get, Url))).GetProperty("items").EnumerateArray()
            .ToList();

        Assert.Equal(2, items.Count);
        var defaults = items.Where(i => i.GetProperty("isDefault").GetBoolean()).ToList();
        Assert.Equal("Office", Assert.Single(defaults).GetProperty("label").GetString());
    }

    [DatabaseFact]
    public async Task Address_rules_area_served_pin_complete_and_length()
    {
        var data = await ProviderTestData.CreateAsync(_factory);
        var customer = await CustomerAsync();

        var disabledArea = await Send(customer, HttpMethod.Post, Url, Body(data.DisabledWard, "Home"), key: true);
        var unknownArea = await Send(customer, HttpMethod.Post, Url, Body(999_999, "Home"), key: true);
        var halfPin = await Send(customer, HttpMethod.Post, Url,
            Body(data.EnabledWard, "Home", latitude: 27.6m), key: true);
        var abroad = await Send(customer, HttpMethod.Post, Url,
            Body(data.EnabledWard, "Home", latitude: 51.5072m, longitude: -0.1276m), key: true);
        var withPin = await Send(customer, HttpMethod.Post, Url,
            Body(data.EnabledWard, "Pinned", latitude: 27.678912m, longitude: 85.316789m), key: true);
        var longLandmark = await Send(customer, HttpMethod.Post, Url,
            Body(data.EnabledWard, "Home", landmark: new string('x', 301)), key: true);

        Assert.Equal("AREA_NOT_ENABLED", await FieldCode(disabledArea));
        Assert.Equal("AREA_UNKNOWN", await FieldCode(unknownArea));
        Assert.Equal("PIN_INCOMPLETE", await FieldCode(halfPin));
        Assert.Equal("PIN_OUTSIDE_NEPAL", await FieldCode(abroad));
        Assert.Equal(HttpStatusCode.Created, withPin.StatusCode);
        var pinned = await Json(withPin);
        Assert.True(pinned.GetProperty("hasPin").GetBoolean());
        Assert.Equal(27.678912m, pinned.GetProperty("latitude").GetDecimal());
        Assert.Equal(85.316789m, pinned.GetProperty("longitude").GetDecimal());
        Assert.Equal("MAX_LENGTH", await FieldCode(longLandmark));
    }

    [DatabaseFact]
    public async Task Editing_needs_the_latest_copy_and_a_served_area()
    {
        var data = await ProviderTestData.CreateAsync(_factory);
        var customer = await CustomerAsync();
        var added = await Send(customer, HttpMethod.Post, Url, Body(data.EnabledWard, "Home"), key: true);
        var addressUrl = Url + "/" + (await Json(added)).GetProperty("addressId").GetString();
        var firstEtag = Etag(added);

        var edited = await Send(customer, HttpMethod.Put, addressUrl, Body(data.SecondWard, "New home"),
            ifMatch: firstEtag);
        var stale = await Send(customer, HttpMethod.Put, addressUrl, Body(data.SecondWard, "Again"),
            ifMatch: firstEtag);
        var toDisabled = await Send(customer, HttpMethod.Put, addressUrl, Body(data.DisabledWard, "Home"),
            ifMatch: Etag(edited));

        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        Assert.Equal("New home", (await Json(edited)).GetProperty("label").GetString());
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal("AREA_NOT_ENABLED", await FieldCode(toDisabled));
    }

    [DatabaseFact]
    public async Task Deleting_hides_the_address_and_the_default_goes_with_it()
    {
        var data = await ProviderTestData.CreateAsync(_factory);
        var customer = await CustomerAsync();
        var added = await Send(customer, HttpMethod.Post, Url, Body(data.EnabledWard, "Home", isDefault: true),
            key: true);
        var addressId = Guid.Parse((await Json(added)).GetProperty("addressId").GetString()!);
        var addressUrl = Url + "/" + addressId;

        var deleted = await Send(customer, HttpMethod.Delete, addressUrl);
        var readAfter = await Send(customer, HttpMethod.Get, addressUrl);
        var deletedAgain = await Send(customer, HttpMethod.Delete, addressUrl);
        var list = await Json(await Send(customer, HttpMethod.Get, Url));

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, readAfter.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deletedAgain.StatusCode);
        Assert.Empty(list.GetProperty("items").EnumerateArray());
        var row = await _factory.WithDbValueAsync(db => db.Set<Address>().SingleAsync(a => a.PublicId == addressId));
        Assert.True(row.IsDeleted);
        Assert.False(row.IsDefault);
    }

    [DatabaseFact]
    public async Task Another_customers_address_is_not_found_and_providers_cannot_use_addresses()
    {
        var data = await ProviderTestData.CreateAsync(_factory);
        var owner = await CustomerAsync();
        var stranger = await CustomerAsync();
        var provider = await TestAccounts.CreateAsync(_factory, [RoleId.Customer, RoleId.IndividualWorker],
            activeRole: RoleId.IndividualWorker, fullName: "Worker");
        var added = await Send(owner, HttpMethod.Post, Url, Body(data.EnabledWard, "Home"), key: true);
        var addressUrl = Url + "/" + (await Json(added)).GetProperty("addressId").GetString();

        var read = await Send(stranger, HttpMethod.Get, addressUrl);
        var edit = await Send(stranger, HttpMethod.Put, addressUrl, Body(data.EnabledWard, "Mine"),
            ifMatch: Etag(added));
        var delete = await Send(stranger, HttpMethod.Delete, addressUrl);
        var providerList = await Send(provider, HttpMethod.Get, Url);

        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, edit.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, providerList.StatusCode);
    }

    [DatabaseFact]
    public async Task An_area_switched_off_later_shows_as_not_served()
    {
        var data = await ProviderTestData.CreateAsync(_factory);
        var customer = await CustomerAsync();
        await Send(customer, HttpMethod.Post, Url, Body(data.EnabledWard, "Home"), key: true);
        await _factory.WithDbAsync(async db =>
        {
            (await db.Set<Ward>().SingleAsync(w => w.Id == data.EnabledWard)).IsEnabled = false;
            await db.SaveChangesAsync();
        });

        var item = (await Json(await Send(customer, HttpMethod.Get, Url))).GetProperty("items")[0];

        Assert.False(item.GetProperty("ward").GetProperty("isEnabled").GetBoolean());
    }

    [DatabaseFact]
    public async Task Sending_the_same_request_twice_adds_one_address()
    {
        var data = await ProviderTestData.CreateAsync(_factory);
        var customer = await CustomerAsync();
        var headers = new Dictionary<string, string> { ["Idempotency-Key"] = Guid.NewGuid().ToString() };
        var body = Body(data.EnabledWard, "Home");

        var first = await _client.SendAsync(customer, HttpMethod.Post, Url, body, headers: headers);
        var second = await _client.SendAsync(customer, HttpMethod.Post, Url, body, headers: headers);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.Equal((await Json(first)).GetProperty("addressId").GetString(),
            (await Json(second)).GetProperty("addressId").GetString());
        var rows = await _factory.WithDbValueAsync(db =>
            db.Set<Address>().CountAsync(a => a.UserId == customer.UserId));
        Assert.Equal(1, rows);
    }

    // ---------- helpers ----------

    private Task<TestAccount> CustomerAsync() =>
        TestAccounts.CreateAsync(_factory, [RoleId.Customer], fullName: "Customer");

    private static object Body(int wardId, string label, bool isDefault = false, decimal? latitude = null,
        decimal? longitude = null, string landmark = "Jhamsikhel, blue gate") =>
        new { label, wardId, streetLandmark = landmark, latitude, longitude, isDefault };

    private Task<HttpResponseMessage> Send(TestAccount account, HttpMethod method, string url, object? body = null,
        string? ifMatch = null, bool key = false) =>
        _client.SendAsync(account, method, url, body, idempotencyKey: key, ifMatch: ifMatch);

    private static string Etag(HttpResponseMessage response) => response.Headers.ETag!.Tag.Trim('"');

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    private static async Task<string?> FieldCode(HttpResponseMessage response)
    {
        var body = await Json(response);
        return body.TryGetProperty("errors", out var errors)
            ? errors.EnumerateObject().First().Value[0].GetString()
            : body.GetProperty("code").GetString();
    }
}
