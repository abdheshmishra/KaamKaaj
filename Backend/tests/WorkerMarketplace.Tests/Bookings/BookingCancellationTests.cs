using System.Net;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;
using static WorkerMarketplace.Tests.Bookings.BookingApi;
using static WorkerMarketplace.Tests.Quotes.QuoteApi;

namespace WorkerMarketplace.Tests.Bookings;

/// <summary>
/// Cancelling before the work starts: free for the customer until the worker sets off, then the visit fee; the
/// provider side cancels with its own reasons and no fee; no cancelling once work has started. Real SQL Server,
/// rolled back.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class BookingCancellationTests : IDisposable
{
    private static readonly object FreeCancel = new { reasonCode = "changed-my-mind", expectedFee = 0 };
    private static readonly object ProviderWithFee = new { reasonCode = "transport-problem", expectedFee = 0 };

    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public BookingCancellationTests()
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
    public async Task Before_the_worker_sets_off_the_customer_cancels_free_and_the_time_is_free_again()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        await SetVisitFeeAsync(world, 200);
        var slot = await world.TomorrowAsync();
        var bookingId = await AcceptedJobAsync(world, customer, worker, slot);

        var preview = await Json(await _client.Get(customer.Account, CancelPreviewOf(bookingId)));
        var cancelled = await Json(await Cancel(customer.Account, bookingId,
            new { reasonCode = "changed-my-mind", expectedFee = 0 }));
        var again = await AcceptedJobAsync(world, customer, worker, slot);

        Assert.True(preview.GetProperty("cancellable").GetBoolean());
        Assert.Equal(0m, preview.GetProperty("fee").GetDecimal());
        Assert.Equal("customer-before-travel-free", preview.GetProperty("policyCode").GetString());
        Assert.Contains("changed-my-mind", Codes(preview));
        Assert.Equal("Cancelled", cancelled.GetProperty("status").GetString());
        Assert.Equal(0m, cancelled.GetProperty("cancellationFee").GetDecimal());
        Assert.NotEqual(bookingId, again);
        var stored = await StoredAsync(bookingId);
        Assert.Equal("Customer", stored.CancelledByRole);
        Assert.Equal("customer-before-travel-free", stored.CancelPolicyCode);
        Assert.Null(stored.CancellationFee);
        Assert.True(stored.CancelCustomerCaused);
        var lastChange = await _factory.WithDbValueAsync(db => db.Set<BookingStatusChange>().AsNoTracking()
            .Where(c => c.BookingId == stored.Id).OrderByDescending(c => c.Id).FirstAsync());
        Assert.Equal("cancel", lastChange.Action);
        Assert.NotNull(lastChange.ReasonCodeId);
    }

    [DatabaseFact]
    public async Task Once_the_worker_sets_off_the_visit_fee_is_due_and_a_changed_fee_is_caught()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        await SetVisitFeeAsync(world, 200);
        var bookingId = await AcceptedJobAsync(world, customer, worker, await world.TomorrowAsync());

        var before = await Json(await _client.Get(customer.Account, CancelPreviewOf(bookingId)));
        await _client.Post(worker.Account, Booking(bookingId) + "/start-travel", new { });
        var staleFee = await Cancel(customer.Account, bookingId, FreeCancel);
        var after = await Json(await _client.Get(customer.Account, CancelPreviewOf(bookingId)));
        var noNote = await Cancel(customer.Account, bookingId, new { reasonCode = "other", expectedFee = 200 });
        var cancelled = await Json(await Cancel(customer.Account, bookingId,
            new { reasonCode = "changed-my-mind", expectedFee = 200 }));
        var code = await _client.Get(customer.Account, Booking(bookingId) + "/otp/arrival");

        Assert.Equal(0m, before.GetProperty("fee").GetDecimal());
        Assert.Equal("CANCELLATION_FEE_CHANGED", await Code(staleFee));
        Assert.Equal(200m, after.GetProperty("fee").GetDecimal());
        Assert.Equal("customer-after-travel-visit-fee", after.GetProperty("policyCode").GetString());
        Assert.NotNull(after.GetProperty("feeReasonText").GetString());
        Assert.Equal("REQUIRED", await FieldCode(noNote, "note"));
        Assert.Equal(200m, cancelled.GetProperty("cancellationFee").GetDecimal());
        Assert.Equal("Unpaid", cancelled.GetProperty("feeStatus").GetString());
        Assert.NotEqual(HttpStatusCode.OK, code.StatusCode);
        Assert.Equal(200m, (await StoredAsync(bookingId)).CancellationFee);
    }

    [DatabaseFact]
    public async Task The_provider_cancels_with_its_own_reasons_and_no_fee()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        await SetVisitFeeAsync(world, 200);
        var bookingId = await AcceptedJobAsync(world, customer, worker, await world.TomorrowAsync());
        await _client.Post(worker.Account, Booking(bookingId) + "/start-travel", new { });

        var preview = await Json(await _client.Get(worker.Account, CancelPreviewOf(bookingId)));
        var withFee = await Cancel(worker.Account, bookingId, ProviderWithFee);
        var customersReason = await Cancel(worker.Account, bookingId, new { reasonCode = "changed-my-mind" });
        var cancelled = await Json(await Cancel(worker.Account, bookingId, new { reasonCode = "transport-problem" }));
        var twice = await Cancel(worker.Account, bookingId, new { reasonCode = "transport-problem" });

        Assert.Equal(0m, preview.GetProperty("fee").GetDecimal());
        Assert.Equal("provider-cancel", preview.GetProperty("reasonList").GetString());
        Assert.Contains("transport-problem", Codes(preview));
        Assert.NotNull(preview.GetProperty("consequenceText").GetString());
        Assert.Equal("NOT_ALLOWED", await FieldCode(withFee, "expectedFee"));
        Assert.Equal("INVALID_VALUE", await FieldCode(customersReason, "reasonCode"));
        Assert.Equal("Cancelled", cancelled.GetProperty("status").GetString());
        Assert.Equal("INVALID_STATE_TRANSITION", await Code(twice));
        var stored = await StoredAsync(bookingId);
        Assert.Equal("Provider", stored.CancelledByRole);
        Assert.Equal("provider-cancel", stored.CancelPolicyCode);
        Assert.Null(stored.CancellationFee);
        Assert.False(stored.CancelCustomerCaused);
    }

    [DatabaseFact]
    public async Task Once_work_starts_there_is_no_cancelling_and_only_the_two_sides_can_cancel()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var stranger = await world.CustomerAsync("Gita Rai");
        var company = await world.CompanyAsync(freeMembers: 0);
        var bikash = await world.MemberAsync(company, "Bikash Rai");
        var worker = await world.WorkerAsync();
        var companyJob = await _client.BookAsync(customer,
            world.Request(customer, company, await world.TomorrowAsync("14:00"), expectedTotal: 700));
        await _client.Post(company.Account, Booking(companyJob) + "/accept", new { });
        var bookingId = await AcceptedJobAsync(world, customer, worker, await world.TomorrowAsync());
        await _client.Post(worker.Account, Booking(bookingId) + "/start-travel", new { });
        var code = await Json(await _client.Get(customer.Account, Booking(bookingId) + "/otp/arrival"));
        await _client.Post(worker.Account, Booking(bookingId) + "/verify-arrival",
            new { code = code.GetProperty("code").GetString() });
        await _client.Post(worker.Account, Booking(bookingId) + "/start-work", new { });

        var preview = await Json(await _client.Get(customer.Account, CancelPreviewOf(bookingId)));
        var tooLate = await Cancel(customer.Account, bookingId, FreeCancel);
        var notTheirs = await Cancel(stranger.Account, bookingId, FreeCancel);
        var byMember = await Cancel(bikash, companyJob, new { reasonCode = "transport-problem" });
        var byAdmin = await Json(await Cancel(company.Account, companyJob, new { reasonCode = "transport-problem" }));

        Assert.False(preview.GetProperty("cancellable").GetBoolean());
        Assert.Empty(preview.GetProperty("reasons").EnumerateArray());
        Assert.Equal("INVALID_STATE_TRANSITION", await Code(tooLate));
        Assert.Equal(HttpStatusCode.NotFound, notTheirs.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, byMember.StatusCode);
        Assert.Equal("Cancelled", byAdmin.GetProperty("status").GetString());
    }

    [DatabaseFact]
    public async Task Cancelling_a_booking_chosen_from_quotes_gives_the_customer_the_request_back()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var requestId = await _client.AskForQuotesAsync(world, customer);
        var quoteId = await _client.QuoteAsync(worker, requestId, Quote(SlotOn(world, 1, "10:00")));
        var selected = await Json(await _client.Post(customer.Account,
            JobRequest(requestId) + $"/quotes/{quoteId}/select", new { versionNo = 1, paymentMethod = "Cash" }));
        var bookingId = selected.GetProperty("publicId").GetString()!;

        var cancelled = await Cancel(customer.Account, bookingId,
            new { reasonCode = "found-someone-else", expectedFee = 0 });
        var request = await Json(await _client.Get(customer.Account, JobRequest(requestId)));

        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        Assert.Equal("QuotesReceived", request.GetProperty("status").GetString());
    }

    [Fact]
    public void An_inspection_visit_costs_the_inspection_fee_once_the_worker_has_set_off()
    {
        var booking = new Booking { BookingType = BookingType.Inspection, InspectionFee = 500, VisitFee = 200 };

        var beforeTravel = BookingCancellationService.CustomerFee(booking);
        booking.EnRouteAt = DateTime.UtcNow;
        var afterTravel = BookingCancellationService.CustomerFee(booking);

        Assert.Equal((0m, "customer-before-travel-free"), beforeTravel);
        Assert.Equal((500m, "customer-after-travel-inspection-fee"), afterTravel);
    }

    // ---------- helpers ----------

    private static string CancelPreviewOf(string bookingId) => Booking(bookingId) + "/cancel-preview";

    private Task<HttpResponseMessage> Cancel(TestAccount account, string bookingId, object body) =>
        _client.Post(account, Booking(bookingId) + "/cancel", body);

    private static List<string?> Codes(System.Text.Json.JsonElement preview) =>
        preview.GetProperty("reasons").EnumerateArray().Select(r => r.GetProperty("code").GetString()).ToList();

    private async Task<string> AcceptedJobAsync(BookingTestWorld world, TestCustomer customer, TestProvider worker,
        (DateTime Start, DateTime End) slot)
    {
        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, slot));
        var accepted = await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { });
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        return bookingId;
    }

    private Task SetVisitFeeAsync(BookingTestWorld world, decimal fee) =>
        _factory.WithDbAsync(async db =>
        {
            var service = await db.Set<Service>().SingleAsync(s => s.PublicId == world.Data.FixedService);
            service.VisitFee = fee;
            await db.SaveChangesAsync();
        });

    private Task<Booking> StoredAsync(string bookingId) =>
        _factory.WithDbValueAsync(db => db.Set<Booking>().AsNoTracking()
            .SingleAsync(b => b.PublicId == Guid.Parse(bookingId)));
}
