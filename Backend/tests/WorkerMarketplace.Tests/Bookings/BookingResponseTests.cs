using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;
using static WorkerMarketplace.Tests.Bookings.BookingApi;

namespace WorkerMarketplace.Tests.Bookings;

/// <summary>
/// The provider's answer to a booking request (accept or decline), the answer deadline, company rules and what each
/// side may see. Real SQL Server, rolled back.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class BookingResponseTests : IDisposable
{
    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public BookingResponseTests()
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
    public async Task The_worker_sees_a_new_request_without_the_street_or_the_customers_phone()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync()));

        var inbox = await Json(await _client.Get(worker.Account, ProviderJobs + "?view=inbox"));
        var detail = await Json(await _client.Get(worker.Account, $"{ProviderJobs}/{bookingId}"));

        var item = Assert.Single(inbox.GetProperty("items").EnumerateArray());
        Assert.Equal(["accept", "reject", "cancel"], Strings(item.GetProperty("allowedActions")));
        Assert.Equal("Sita", item.GetProperty("customer").GetProperty("firstName").GetString());
        Assert.Equal("Test Metro", item.GetProperty("area").GetProperty("municipality").GetString());
        Assert.True(inbox.GetProperty("onDuty").GetBoolean());
        var address = detail.GetProperty("address");
        Assert.Equal(JsonValueKind.Null, address.GetProperty("text").ValueKind);
        Assert.Equal(JsonValueKind.Null, address.GetProperty("latitude").ValueKind);
        Assert.Equal(1, address.GetProperty("wardNo").GetInt32());
        Assert.Equal(JsonValueKind.Null, detail.GetProperty("customer").GetProperty("phone").ValueKind);
    }

    [DatabaseFact]
    public async Task The_map_pin_is_shown_to_the_worker_only_inside_the_contact_window()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync()));
        await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { });

        var accepted = (await Json(await _client.Get(worker.Account, $"{ProviderJobs}/{bookingId}"))).GetProperty("address");
        var cancel = await _client.Post(customer.Account, Booking(bookingId) + "/cancel",
            new { reasonCode = "changed-my-mind", expectedFee = 0 });
        var cancelled = (await Json(await _client.Get(worker.Account, $"{ProviderJobs}/{bookingId}"))).GetProperty("address");
        var customerView = (await Json(await _client.Get(customer.Account, Booking(bookingId)))).GetProperty("address");

        Assert.Equal(27.678912m, accepted.GetProperty("latitude").GetDecimal());
        Assert.Equal(JsonValueKind.Number, accepted.GetProperty("longitude").ValueKind);
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        Assert.Equal(JsonValueKind.Null, cancelled.GetProperty("latitude").ValueKind);
        Assert.Equal(JsonValueKind.Null, cancelled.GetProperty("longitude").ValueKind);
        Assert.Equal(JsonValueKind.String, cancelled.GetProperty("text").ValueKind); // the street stays (§0.5)
        Assert.Equal(27.678912m, customerView.GetProperty("latitude").GetDecimal()); // the customer always sees their own
    }

    [DatabaseFact]
    public async Task Accepting_shows_both_sides_the_contact_details_and_a_second_accept_is_refused()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync()));

        var accepted = await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { });
        var again = await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { });
        var customerView = await Json(await _client.Get(customer.Account, Booking(bookingId)));
        var workerView = await Json(await _client.Get(worker.Account, $"{ProviderJobs}/{bookingId}"));
        var timeline = await Json(await _client.Get(worker.Account, Booking(bookingId) + "/timeline"));

        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        Assert.Equal("Accepted", (await Json(accepted)).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        var conflict = await Json(again);
        Assert.Equal("ALREADY_ACCEPTED", conflict.GetProperty("code").GetString());
        Assert.Equal("Accepted", conflict.GetProperty("currentStatus").GetString());
        Assert.StartsWith("+977", customerView.GetProperty("contact").GetProperty("providerPhone").GetString());
        Assert.Equal("Jhamsikhel, near Cafe 22, Test Metro-1",
            workerView.GetProperty("address").GetProperty("text").GetString());
        Assert.StartsWith("+977", workerView.GetProperty("customer").GetProperty("phone").GetString());
        var actions = timeline.GetProperty("items").EnumerateArray()
            .Select(i => i.GetProperty("action").GetString()).ToList();
        Assert.Equal(["create", "accept"], actions);
    }

    [DatabaseFact]
    public async Task Declining_needs_a_listed_reason_and_cancels_the_request()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync()));
        var url = Booking(bookingId) + "/reject";

        var otherWithoutNote = await _client.Post(worker.Account, url, new { reasonCode = "other" });
        var unknownReason = await _client.Post(worker.Account, url, new { reasonCode = "too-far-away" });
        var declined = await _client.Post(worker.Account, url, new { reasonCode = "not-available" });
        var acceptAfter = await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { });
        var cancelledList = await Json(await _client.Get(customer.Account, BookingsUrl + "?group=cancelled"));
        var customerView = await Json(await _client.Get(customer.Account, Booking(bookingId)));

        Assert.Equal("REQUIRED", await FieldCode(otherWithoutNote, "note"));
        Assert.Equal("INVALID_VALUE", await FieldCode(unknownReason, "reasonCode"));
        Assert.Equal(HttpStatusCode.OK, declined.StatusCode);
        var summary = await Json(declined);
        Assert.Equal("Cancelled", summary.GetProperty("status").GetString());
        Assert.Empty(summary.GetProperty("allowedActions").EnumerateArray());
        var conflict = await Json(acceptAfter);
        Assert.Equal("INVALID_STATE_TRANSITION", conflict.GetProperty("code").GetString());
        Assert.Equal("Cancelled", conflict.GetProperty("currentStatus").GetString());
        Assert.Single(cancelledList.GetProperty("items").EnumerateArray());
        var cancellation = customerView.GetProperty("cancellation");
        Assert.Equal("Provider", cancellation.GetProperty("byRole").GetString());
        Assert.Equal("Not available at that time", cancellation.GetProperty("reasonLabel").GetString());
    }

    [DatabaseFact]
    public async Task An_unanswered_request_is_cancelled_by_the_timer_once_the_answer_time_has_passed()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync()));
        _factory.Clock.Advance(TimeSpan.FromMinutes(241));

        var lateAccept = await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { });
        var cancelled = await RunTimersAsync();
        var secondRun = await RunTimersAsync();

        Assert.Equal("RESPONSE_WINDOW_EXPIRED", await Code(lateAccept));
        // The timer works on the whole database, so other waiting requests may expire in the same run.
        Assert.True(cancelled >= 1);
        Assert.Equal(0, secondRun);
        var booking = await _factory.WithDbValueAsync(db =>
            db.Set<Booking>().SingleAsync(b => b.PublicId == Guid.Parse(bookingId)));
        Assert.Equal(BookingStatus.Cancelled, booking.Status);
        Assert.Equal(ActorRoles.System, booking.CancelledByRole);
        Assert.Equal(BookingTimers.NoResponsePolicy, booking.CancelPolicyCode);
        var lastChange = await _factory.WithDbValueAsync(db => db.Set<BookingStatusChange>()
            .Where(h => h.BookingId == booking.Id).OrderByDescending(h => h.Id).FirstAsync());
        Assert.Equal("expire", lastChange.Action);
        Assert.Null(lastChange.ActorUserId);
    }

    [DatabaseFact]
    public async Task A_company_accept_waits_for_a_member_to_be_assigned()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var company = await world.CompanyAsync(freeMembers: 1);
        var slot = await world.TomorrowAsync();
        var bookingId = await _client.BookAsync(customer, world.Request(customer, company, slot, expectedTotal: 700));

        var newJobs = await Json(await _client.Get(company.Account, CompanyJobs + "?view=new"));
        var accepted = await Json(await _client.Post(company.Account, Booking(bookingId) + "/accept", new { }));
        var needsAction = await Json(await _client.Get(company.Account, CompanyJobs + "?view=needs-action"));
        var customerView = await Json(await _client.Get(customer.Account, Booking(bookingId)));

        Assert.Equal(bookingId, Assert.Single(newJobs.GetProperty("items").EnumerateArray())
            .GetProperty("publicId").GetString());
        Assert.Equal("Assigned", accepted.GetProperty("status").GetString());
        Assert.Equal(slot.Start.AddMinutes(-120), accepted.GetProperty("assignDueAtUtc").GetDateTime());
        var item = Assert.Single(needsAction.GetProperty("items").EnumerateArray());
        Assert.Equal("assign-member", item.GetProperty("needsAction").GetString());
        var contact = customerView.GetProperty("contact");
        Assert.Equal("+9779801111111", contact.GetProperty("companyPhone").GetString());
        Assert.Equal(JsonValueKind.Null, contact.GetProperty("memberPhone").ValueKind);
    }

    [DatabaseFact]
    public async Task A_company_with_one_free_member_cannot_take_two_jobs_at_the_same_time()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var first = await world.CustomerAsync();
        var second = await world.CustomerAsync("Gita Rai");
        var company = await world.CompanyAsync(freeMembers: 1);
        var slot = await world.TomorrowAsync();

        // Requests not yet accepted don't use up a member, so both can be sent.
        var firstId = await _client.BookAsync(first, world.Request(first, company, slot, expectedTotal: 700));
        var secondId = await _client.BookAsync(second, world.Request(second, company, slot, expectedTotal: 700));
        var firstAccept = await _client.Post(company.Account, Booking(firstId) + "/accept", new { });
        var secondAccept = await _client.Post(company.Account, Booking(secondId) + "/accept", new { });

        Assert.Equal(HttpStatusCode.OK, firstAccept.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, secondAccept.StatusCode);
        Assert.Equal("COMPANY_NO_AVAILABLE_MEMBER", await Code(secondAccept));
    }

    [DatabaseFact]
    public async Task A_company_with_no_free_member_cannot_be_booked()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var company = await world.CompanyAsync(freeMembers: 0);

        var response = await _client.Post(customer.Account, BookingsUrl,
            world.Request(customer, company, await world.TomorrowAsync(), expectedTotal: 700));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("COMPANY_NO_AVAILABLE_MEMBER", await Code(response));
    }

    [DatabaseFact]
    public async Task Customers_cannot_answer_and_other_providers_cannot_see_the_job()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var otherWorker = await world.WorkerAsync();
        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync()));

        var byCustomer = await _client.Post(customer.Account, Booking(bookingId) + "/accept", new { });
        var byOtherWorker = await _client.Post(otherWorker.Account, Booking(bookingId) + "/accept", new { });
        var otherWorkerDetail = await _client.Get(otherWorker.Account, $"{ProviderJobs}/{bookingId}");

        Assert.Equal(HttpStatusCode.Forbidden, byCustomer.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, byOtherWorker.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherWorkerDetail.StatusCode);
    }

    [DatabaseFact]
    public async Task The_worker_sees_the_commission_and_net_amount_taken_when_the_booking_was_made()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        await world.SetCommissionAsync(10m);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync()));
        await world.SetCommissionAsync(20m);

        var price = (await Json(await _client.Get(worker.Account, $"{ProviderJobs}/{bookingId}")))
            .GetProperty("priceSummary");

        Assert.Equal(10m, price.GetProperty("commissionPercent").GetDecimal());
        Assert.Equal(540m, price.GetProperty("estimatedNet").GetDecimal());
    }

    private async Task<int> RunTimersAsync()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<BookingTimers>()
            .CancelUnansweredRequestsAsync(CancellationToken.None);
    }
}
