using System.Net;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Communication;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;
using static WorkerMarketplace.Tests.Bookings.BookingApi;

namespace WorkerMarketplace.Tests.Bookings;

/// <summary>
/// The customer's side of a fixed-price booking: price preview, sending the request, and reading it back.
/// Real SQL Server, rolled back.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class BookingRequestTests : IDisposable
{
    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public BookingRequestTests()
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
    public async Task Price_preview_shows_the_total_and_the_four_hour_answer_window()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync(rate: 650);
        var slot = await world.TomorrowAsync();

        var response = await _client.Post(customer.Account, Preview, world.Preview(customer, worker, slot));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var preview = await Json(response);
        Assert.Equal("Fixed", preview.GetProperty("priceBasis").GetString());
        Assert.Equal(650m, preview.GetProperty("estimatedTotal").GetDecimal());
        Assert.Equal(650m, Assert.Single(preview.GetProperty("lines").EnumerateArray()).GetProperty("amount")
            .GetDecimal());
        Assert.Equal(240, preview.GetProperty("responseWindowMinutes").GetInt32());
        Assert.Equal("AfterCompletion", preview.GetProperty("paymentTiming").GetString());
    }

    [DatabaseFact]
    public async Task Price_preview_refuses_a_quantity_for_a_fixed_price_service_and_a_time_off_the_grid()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var slot = await world.TomorrowAsync();
        var offGrid = (slot.Start.AddMinutes(10), slot.End.AddMinutes(10));

        var withQuantity = await _client.Post(customer.Account, Preview,
            world.Preview(customer, worker, slot, quantity: 2));
        var wrongTime = await _client.Post(customer.Account, Preview, world.Preview(customer, worker, offGrid));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, withQuantity.StatusCode);
        Assert.Equal("NOT_ALLOWED", await FieldCode(withQuantity, "quantity"));
        Assert.Equal("INVALID_VALUE", await FieldCode(wrongTime, "slotStartUtc"));
    }

    [DatabaseFact]
    public async Task Another_customers_address_cannot_be_used()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var owner = await world.CustomerAsync();
        var stranger = await world.CustomerAsync("Gita Rai");
        var worker = await world.WorkerAsync();
        var slot = await world.TomorrowAsync();
        var withOwnersAddress = new TestCustomer(stranger.Account, owner.AddressId);

        var preview = await _client.Post(stranger.Account, Preview, world.Preview(withOwnersAddress, worker, slot));
        var create = await _client.Post(stranger.Account, BookingsUrl, world.Request(withOwnersAddress, worker, slot));

        Assert.Equal(HttpStatusCode.NotFound, preview.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, create.StatusCode);
    }

    [DatabaseFact]
    public async Task Sending_a_request_saves_it_as_requested_with_one_history_row_and_one_message()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var slot = await world.TomorrowAsync();

        var response = await _client.Post(customer.Account, BookingsUrl, world.Request(customer, worker, slot));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var summary = await Json(response);
        var bookingId = summary.GetProperty("publicId").GetString()!;
        Assert.EndsWith("/api/v1/bookings/" + bookingId, response.Headers.Location!.ToString());
        Assert.StartsWith("WM-", summary.GetProperty("bookingNumber").GetString());
        Assert.Equal("Requested", summary.GetProperty("status").GetString());
        Assert.Equal(600m, summary.GetProperty("estimatedTotal").GetDecimal());
        Assert.Equal(["cancel"], Strings(summary.GetProperty("allowedActions")));

        var saved = await _factory.WithDbValueAsync(db =>
            db.Set<Booking>().SingleAsync(b => b.PublicId == Guid.Parse(bookingId)));
        Assert.Equal(slot.Start, saved.SlotStart);
        Assert.Equal("Jhamsikhel, near Cafe 22, Test Metro-1", saved.AddressText);
        Assert.Equal(600m, saved.UnitPrice);
        Assert.Equal(PaymentMethod.Cash, saved.PaymentMethod);
        var history = await _factory.WithDbValueAsync(db =>
            db.Set<BookingStatusChange>().Where(h => h.BookingId == saved.Id).ToListAsync());
        var created = Assert.Single(history);
        Assert.Null(created.FromStatus);
        Assert.Equal("create", created.Action);
        Assert.Equal(ActorRoles.Customer, created.ActorRole);
        var messages = await _factory.WithDbValueAsync(db =>
            db.Set<OutboxMessage>().CountAsync(m => m.IdempotencyKey == "booking.requested:" + bookingId));
        Assert.Equal(1, messages);
    }

    [DatabaseFact]
    public async Task A_request_is_refused_when_the_price_changed_since_the_preview()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync(rate: 700);
        var slot = await world.TomorrowAsync();

        var response = await _client.Post(customer.Account, BookingsUrl,
            world.Request(customer, worker, slot, expectedTotal: 600));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await Json(response);
        Assert.Equal("PRICE_CHANGED", problem.GetProperty("code").GetString());
        Assert.Equal(700m, problem.GetProperty("preview").GetProperty("estimatedTotal").GetDecimal());
        var bookings = await _factory.WithDbValueAsync(db =>
            db.Set<Booking>().CountAsync(b => b.CustomerUserId == customer.Account.UserId));
        Assert.Equal(0, bookings);
    }

    [DatabaseFact]
    public async Task A_worker_already_asked_for_that_time_cannot_be_asked_again()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var first = await world.CustomerAsync();
        var second = await world.CustomerAsync("Gita Rai");
        var worker = await world.WorkerAsync();
        var slot = await world.TomorrowAsync();
        var overlapping = (slot.Start.AddMinutes(60), slot.End.AddMinutes(60));
        await _client.BookAsync(first, world.Request(first, worker, slot));

        var response = await _client.Post(second.Account, BookingsUrl, world.Request(second, worker, overlapping));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("SLOT_TAKEN", await Code(response));
    }

    [DatabaseFact]
    public async Task Customers_must_finish_their_profile_and_restricted_customers_cannot_book()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var unfinished = await world.CustomerAsync("Sita Sharma", UserStatus.PendingProfile);
        var restricted = await world.CustomerAsync("Gita Rai", UserStatus.Restricted);
        var worker = await world.WorkerAsync();
        var slot = await world.TomorrowAsync();

        var fromUnfinished = await _client.Post(unfinished.Account, BookingsUrl,
            world.Request(unfinished, worker, slot));
        var fromRestricted = await _client.Post(restricted.Account, BookingsUrl,
            world.Request(restricted, worker, slot));

        Assert.Equal(HttpStatusCode.Forbidden, fromUnfinished.StatusCode);
        Assert.Equal("PROFILE_INCOMPLETE", await Code(fromUnfinished));
        Assert.Equal(HttpStatusCode.Forbidden, fromRestricted.StatusCode);
        Assert.Equal("ACCOUNT_RESTRICTED", await Code(fromRestricted));
    }

    [DatabaseFact]
    public async Task A_request_with_a_status_or_total_field_is_refused()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var slot = await world.TomorrowAsync();
        var body = new
        {
            serviceId = world.Data.FixedService, providerId = worker.Provider.PublicId, addressId = customer.AddressId,
            slotStartUtc = slot.Start, slotEndUtc = slot.End, description = "Leak", paymentMethod = "Cash",
            expectedEstimatedTotal = 600, status = "Completed",
        };

        var response = await _client.Post(customer.Account, BookingsUrl, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [DatabaseFact]
    public async Task The_eleventh_request_in_an_hour_is_rate_limited()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var invalid = new { description = "Leak" };
        for (var i = 0; i < 10; i++)
        {
            await _client.Post(customer.Account, BookingsUrl, invalid);
        }

        var eleventh = await _client.Post(customer.Account, BookingsUrl, invalid);

        Assert.Equal(HttpStatusCode.TooManyRequests, eleventh.StatusCode);
    }

    [DatabaseFact]
    public async Task The_customer_sees_the_booking_in_upcoming_and_others_cannot_see_it()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var stranger = await world.CustomerAsync("Gita Rai");
        var worker = await world.WorkerAsync();
        var slot = await world.TomorrowAsync();
        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, slot));

        var upcoming = await Json(await _client.Get(customer.Account, BookingsUrl + "?group=upcoming"));
        var cancelled = await Json(await _client.Get(customer.Account, BookingsUrl + "?group=cancelled"));
        var detail = await _client.Get(customer.Account, Booking(bookingId));
        var strangerDetail = await _client.Get(stranger.Account, Booking(bookingId));
        var strangerTimeline = await _client.Get(stranger.Account, Booking(bookingId) + "/timeline");

        var item = Assert.Single(upcoming.GetProperty("items").EnumerateArray());
        Assert.Equal(bookingId, item.GetProperty("publicId").GetString());
        Assert.Equal("Hari T.", item.GetProperty("provider").GetProperty("displayName").GetString());
        Assert.Empty(cancelled.GetProperty("items").EnumerateArray());
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        Assert.NotNull(detail.Headers.ETag);
        var body = await Json(detail);
        Assert.Equal("Home", body.GetProperty("address").GetProperty("label").GetString());
        Assert.Equal(System.Text.Json.JsonValueKind.Null,
            body.GetProperty("contact").GetProperty("providerPhone").ValueKind);
        Assert.Equal(HttpStatusCode.NotFound, strangerDetail.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, strangerTimeline.StatusCode);
    }
}
