using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Quotes;
using WorkerMarketplace.Tests.Bookings;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;
using WorkerMarketplace.Tests.Providers;
using WorkerMarketplace.Tests.Files;
using static WorkerMarketplace.Tests.Bookings.BookingApi;
using static WorkerMarketplace.Tests.Quotes.QuoteApi;

namespace WorkerMarketplace.Tests.Quotes;

/// <summary>
/// Prices on a booking: after an inspection visit, on site for a "starting from" service, and extra work found while
/// working; the customer's approve / turn down, the provider taking a price back, and the new-price timer.
/// Real SQL Server, rolled back.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class BookingQuoteTests : IDisposable
{
    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public BookingQuoteTests()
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
    public async Task After_the_inspection_the_customer_approves_a_changed_price_and_work_starts()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await InspectionBookingAsync(world, customer, worker);
        await ArriveAsync(customer, worker.Account, bookingId);

        var tooEarly = await SendPrice(worker.Account, bookingId, "AfterInspection");
        var inspecting = await Json(await Step(worker.Account, bookingId, "start-inspection"));
        var first = await Json(await SendPrice(worker.Account, bookingId, "AfterInspection"));
        var quoteId = first.GetProperty("quote").GetProperty("quoteId").GetString()!;
        var second = await SendPrice(worker.Account, bookingId, "AfterInspection");
        var withTime = await _client.Post(worker.Account, Versions(quoteId), Quote(SlotOn(world, 1, "10:00")));
        var revised = await _client.Post(worker.Account, Versions(quoteId), Revision(2000));
        var approveOld = await Decide(customer.Account, quoteId, 1, "approve");
        var byProvider = await Decide(worker.Account, quoteId, 2, "approve");
        var approved = await Json(await Decide(customer.Account, quoteId, 2, "approve"));
        var working = await Json(await Step(worker.Account, bookingId, "start-work"));
        var list = await Json(await _client.Get(customer.Account, Booking(bookingId) + "/quotes"));

        Assert.Equal("INVALID_STATE_TRANSITION", await Code(tooEarly));
        Assert.Equal("Inspection", inspecting.GetProperty("status").GetString());
        Assert.Contains("submit-quote", Strings(inspecting.GetProperty("allowedActions")));
        Assert.Equal("QuotationPending", first.GetProperty("booking").GetProperty("status").GetString());
        Assert.Equal("QUOTE_EXISTS", await Code(second));
        Assert.Equal("NOT_ALLOWED", await FieldCode(withTime, "proposedSlotStartUtc"));
        Assert.Equal(HttpStatusCode.Created, revised.StatusCode);
        Assert.Equal("QUOTE_SUPERSEDED", await Code(approveOld));
        Assert.Equal(HttpStatusCode.Forbidden, byProvider.StatusCode);
        Assert.Equal("QuotationApproved", approved.GetProperty("booking").GetProperty("status").GetString());
        Assert.Equal("InProgress", working.GetProperty("status").GetString());
        var versions = Assert.Single(list.GetProperty("items").EnumerateArray()).GetProperty("versions");
        Assert.Equal(["Superseded", "Approved"], Statuses(versions));
        Assert.Equal(3700m, versions[0].GetProperty("total").GetDecimal());
        Assert.Equal(1700m, list.GetProperty("currentTotal").GetDecimal());
        Assert.Equal("Customer", versions[1].GetProperty("decision").GetProperty("decidedByRole").GetString());
    }

    [DatabaseFact]
    public async Task Extra_work_holds_back_handing_in_until_the_customer_decides()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await WorkingInspectionJobAsync(world, customer, worker);

        var extra = await Json(await SendPrice(worker.Account, bookingId, "ExtraWork", labour: 1000, discount: 0));
        var extraId = extra.GetProperty("quote").GetProperty("quoteId").GetString()!;
        var handIn = new { notes = "Finished the damp treatment." };
        var blocked = await Step(worker.Account, bookingId, "submit-work", handIn);
        var whileWaiting = await Json(await _client.Get(worker.Account, Booking(bookingId) + "/quotes"));
        var approved = await Json(await Decide(customer.Account, extraId, 1, "approve"));
        var secondExtra = await Json(await SendPrice(worker.Account, bookingId, "ExtraWork", labour: 500, discount: 0));
        var secondId = secondExtra.GetProperty("quote").GetProperty("quoteId").GetString()!;
        var turnedDown = await Json(await Decide(customer.Account, secondId, 1, "reject", new { note = "Not now." }));
        var handedIn = await Step(worker.Account, bookingId, "submit-work", handIn);

        Assert.Equal("InProgress", extra.GetProperty("booking").GetProperty("status").GetString());
        Assert.Equal("EXTRA_WORK_QUOTE_PENDING", await Code(blocked));
        Assert.Equal(1, whileWaiting.GetProperty("pendingCount").GetInt32());
        Assert.Equal(3700m, whileWaiting.GetProperty("currentTotal").GetDecimal());
        Assert.Equal(4700m, approved.GetProperty("booking").GetProperty("estimatedTotal").GetDecimal());
        Assert.Equal("InProgress", turnedDown.GetProperty("booking").GetProperty("status").GetString());
        Assert.Equal("The provider will finish only the original work.",
            turnedDown.GetProperty("outcomeText").GetString());
        Assert.Equal(HttpStatusCode.OK, handedIn.StatusCode);
        Assert.Equal(4700m, (await StoredAsync(bookingId)).EstimatedTotal);
    }

    [DatabaseFact]
    public async Task Turning_down_the_price_ends_the_job_or_asks_for_a_new_one_until_the_third()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        await SetInspectionFeeAsync(world, 500);

        var ending = await PricedInspectionAsync(world, customer, worker);
        var noOutcome = await Decide(customer.Account, ending.QuoteId, 1, "reject", new { });
        var ended = await Json(await Decide(customer.Account, ending.QuoteId, 1, "reject", new { outcome = "end" }));

        var asking = await PricedInspectionAsync(world, customer, worker);
        var askedOnce = await Json(await Decide(customer.Account, asking.QuoteId, 1, "reject",
            new { outcome = "ask-new-price" }));
        await _client.Post(worker.Account, Versions(asking.QuoteId), Revision(1800));
        await Decide(customer.Account, asking.QuoteId, 2, "reject", new { outcome = "ask-new-price" });
        await _client.Post(worker.Account, Versions(asking.QuoteId), Revision(1600));
        var third = await Json(await Decide(customer.Account, asking.QuoteId, 3, "reject",
            new { outcome = "ask-new-price" }));

        Assert.Equal("REQUIRED", await FieldCode(noOutcome, "outcome"));
        Assert.Equal("Cancelled", ended.GetProperty("booking").GetProperty("status").GetString());
        var endedBooking = await StoredAsync(ending.BookingId);
        Assert.Equal(500m, endedBooking.CancellationFee);
        Assert.True(endedBooking.CancelCustomerCaused);
        Assert.Equal("Inspection", askedOnce.GetProperty("booking").GetProperty("status").GetString());
        Assert.Equal("Cancelled", third.GetProperty("booking").GetProperty("status").GetString());
        Assert.Equal("third-price-rejected", (await StoredAsync(asking.BookingId)).CancelPolicyCode);
    }

    [DatabaseFact]
    public async Task Without_a_new_price_in_24_hours_the_job_is_cancelled_on_the_providers_side()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var waiting = await PricedInspectionAsync(world, customer, worker);
        var answered = await PricedInspectionAsync(world, customer, worker, "14:00");
        await Decide(customer.Account, waiting.QuoteId, 1, "reject", new { outcome = "ask-new-price" });
        await Decide(customer.Account, answered.QuoteId, 1, "reject", new { outcome = "ask-new-price" });
        await _client.Post(worker.Account, Versions(answered.QuoteId), Revision(1800));

        _factory.Clock.Advance(TimeSpan.FromHours(23));
        var tooSoon = await RunTimerAsync();
        _factory.Clock.Advance(TimeSpan.FromHours(2));
        var cancelled = await RunTimerAsync();

        Assert.Equal(0, tooSoon);
        Assert.Equal(1, cancelled);
        var lapsed = await StoredAsync(waiting.BookingId);
        Assert.Equal(BookingStatus.Cancelled, lapsed.Status);
        Assert.Equal("no-new-price", lapsed.CancelPolicyCode);
        Assert.Null(lapsed.NewPriceDueAt);
        Assert.Equal(BookingStatus.QuotationPending, (await StoredAsync(answered.BookingId)).Status);
    }

    [DatabaseFact]
    public async Task A_starting_from_job_gets_its_price_on_site_and_taking_it_back_cancels()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        await _factory.WithDbAsync(async db =>
        {
            var service = await db.Set<Service>().SingleAsync(s => s.PublicId == world.Data.FixedService);
            service.PriceBasis = PriceBasis.StartingFrom;
            await db.SaveChangesAsync();
        });
        var approvedJob = await StartingFromJobAsync(world, customer, worker);
        var withdrawnJob = await StartingFromJobAsync(world, customer, worker, "14:00");

        var blockedStart = await Step(worker.Account, approvedJob, "start-work");
        var below = await SendPrice(worker.Account, approvedJob, "Initial", labour: 400, discount: 0);
        var onSite = await Json(await SendPrice(worker.Account, approvedJob, "Initial", labour: 800, discount: 0));
        var onSiteId = onSite.GetProperty("quote").GetProperty("quoteId").GetString()!;
        await Decide(customer.Account, onSiteId, 1, "approve");
        var started = await Step(worker.Account, approvedJob, "start-work");

        var other = await Json(await SendPrice(worker.Account, withdrawnJob, "Initial", labour: 900, discount: 0));
        var otherId = other.GetProperty("quote").GetProperty("quoteId").GetString()!;
        var noReason = await _client.Post(worker.Account, $"/api/v1/quotes/{otherId}/versions/1/withdraw", new { });
        var withdrawn = await Json(await _client.Post(worker.Account, $"/api/v1/quotes/{otherId}/versions/1/withdraw",
            new { reasonCode = "transport-problem" }));
        var again = await _client.Post(worker.Account, $"/api/v1/quotes/{otherId}/versions/1/withdraw",
            new { reasonCode = "transport-problem" });

        Assert.Equal(HttpStatusCode.Conflict, blockedStart.StatusCode);
        Assert.Equal("QUOTE_BELOW_STARTING_PRICE", await Code(below));
        Assert.Equal("OnSite", onSite.GetProperty("quote").GetProperty("purpose").GetString());
        Assert.Equal(HttpStatusCode.OK, started.StatusCode);
        Assert.Equal("REQUIRED", await FieldCode(noReason, "reasonCode"));
        Assert.Equal("Withdrawn", withdrawn.GetProperty("quote").GetProperty("status").GetString());
        Assert.Equal("Cancelled", withdrawn.GetProperty("booking").GetProperty("status").GetString());
        Assert.Equal("INVALID_STATE_TRANSITION", await Code(again));
        var cancelled = await StoredAsync(withdrawnJob);
        Assert.Equal("Provider", cancelled.CancelledByRole);
        Assert.Equal(0m, cancelled.CancellationFee);
    }

    [DatabaseFact]
    public async Task Taking_back_the_inspection_price_returns_to_the_inspection()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var job = await PricedInspectionAsync(world, customer, worker);

        var byCustomer = await _client.Post(customer.Account, $"/api/v1/quotes/{job.QuoteId}/versions/1/withdraw",
            new { });
        var withdrawn = await Json(await _client.Post(worker.Account,
            $"/api/v1/quotes/{job.QuoteId}/versions/1/withdraw", new { }));
        var approveWithdrawn = await Decide(customer.Account, job.QuoteId, 1, "approve");

        Assert.Equal(HttpStatusCode.Forbidden, byCustomer.StatusCode);
        Assert.Equal("Inspection", withdrawn.GetProperty("booking").GetProperty("status").GetString());
        Assert.Equal("INVALID_STATE_TRANSITION", await Code(approveWithdrawn));
        Assert.NotNull((await StoredAsync(job.BookingId)).NewPriceDueAt);
    }

    [DatabaseFact]
    public async Task A_company_member_flags_extra_work_and_the_admins_price_answers_it()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var company = await world.CompanyAsync(freeMembers: 0);
        var bikash = await world.MemberAsync(company, "Bikash Rai");
        var worker = await world.WorkerAsync();
        var bookingId = await _client.BookAsync(customer,
            world.Request(customer, company, await world.TomorrowAsync(), expectedTotal: 700));
        await _client.Post(company.Account, Booking(bookingId) + "/accept", new { });
        await _client.Post(company.Account, Booking(bookingId) + "/assign", new { memberUserId = bikash.PublicId });
        await ArriveAsync(customer, bikash, bookingId);
        await Step(bikash, bookingId, "start-work");
        var photo = await new ProviderJourney(_factory, _client, world.Data)
            .UploadAsync(bikash, TestImages.JpegWithGps(), "BookingPhoto");

        var memberView = await Json(await _client.Get(bikash, $"{ProviderJobs}/{bookingId}"));
        var memberPrice = await SendPrice(bikash, bookingId, "ExtraWork");
        var emptyNote = await _client.Post(bikash, Booking(bookingId) + "/extra-work-flags", new { note = " " });
        var flagged = await _client.Post(bikash, Booking(bookingId) + "/extra-work-flags",
            new { note = "Pipe behind the sink is cracked.", uploadIds = new[] { photo } });
        var flag = await Json(flagged);
        var needsAction = await Json(await _client.Get(company.Account, CompanyJobs + "?view=needs-action"));
        var adminView = await Json(await _client.Get(company.Account, $"{CompanyJobs}/{bookingId}"));
        var answer = await _client.Post(company.Account, Booking(bookingId) + "/quotes", new
        {
            purpose = "ExtraWork",
            extraWorkFlagId = flag.GetProperty("flagId").GetString(),
            items = new[] { new { itemType = "Labour", description = "Replace pipe", quantity = 1, unit = "job",
                unitPrice = 900 } },
        });
        var afterAnswer = await Json(await _client.Get(company.Account, CompanyJobs + "?view=needs-action"));
        var adminAfter = await Json(await _client.Get(company.Account, $"{CompanyJobs}/{bookingId}"));
        var byWorker = await _client.Post(worker.Account, Booking(bookingId) + "/extra-work-flags",
            new { note = "Not my job." });

        Assert.Contains("flag-extra-work", Strings(memberView.GetProperty("allowedActions")));
        Assert.Equal(HttpStatusCode.Forbidden, memberPrice.StatusCode);
        Assert.Equal("REQUIRED", await FieldCode(emptyNote, "note"));
        Assert.Equal(HttpStatusCode.Created, flagged.StatusCode);
        Assert.False(flag.GetProperty("resolved").GetBoolean());
        Assert.Equal("extra-work-flagged", Assert.Single(needsAction.GetProperty("items").EnumerateArray())
            .GetProperty("needsAction").GetString());
        var open = Assert.Single(adminView.GetProperty("openExtraWorkFlags").EnumerateArray());
        Assert.Equal("Pipe behind the sink is cracked.", open.GetProperty("note").GetString());
        Assert.Equal("Bikash", open.GetProperty("flaggedBy").GetString());
        Assert.Equal(flag.GetProperty("flagId").GetString(), open.GetProperty("flagId").GetString());
        Assert.Equal(HttpStatusCode.Created, answer.StatusCode);
        Assert.Empty(adminAfter.GetProperty("openExtraWorkFlags").EnumerateArray());
        Assert.Empty(afterAnswer.GetProperty("items").EnumerateArray());
        Assert.Equal(HttpStatusCode.Forbidden, byWorker.StatusCode);
        // Only this test's note: the shared development database may hold others.
        var flagId = Guid.Parse(flag.GetProperty("flagId").GetString()!);
        var stored = await _factory.WithDbValueAsync(db => db.Set<ExtraWorkFlag>().AsNoTracking()
            .SingleAsync(f => f.PublicId == flagId));
        Assert.NotNull(stored.ResolvedQuoteVersionId);
        Assert.Equal(1, await _factory.WithDbValueAsync(db => db.Set<BookingFile>()
            .CountAsync(f => f.BookingId == stored.BookingId && f.Kind == BookingFileKind.ExtraWorkPhoto)));
    }

    // ---------- helpers ----------

    /// <summary>A price on a booking: labour less 300 discount (the default 4000 makes 3700).</summary>
    private static object PriceOnBooking(string? purpose, decimal labour = 4000, decimal discount = 300) => new
    {
        purpose,
        items = new[] { new { itemType = "Labour", description = "Damp treatment", quantity = 1, unit = "job",
            unitPrice = labour } },
        discount,
        estimatedDuration = "1 day",
    };

    /// <summary>A new version keeps the quote's purpose, so none is sent: labour less 300.</summary>
    private static object Revision(decimal labour) => new
    {
        items = new[] { new { itemType = "Labour", description = "Damp treatment", quantity = 1, unit = "job",
            unitPrice = labour } },
        discount = 300,
    };

    private Task<HttpResponseMessage> SendPrice(TestAccount account, string bookingId, string purpose,
        decimal labour = 4000, decimal discount = 300) =>
        _client.Post(account, Booking(bookingId) + "/quotes", PriceOnBooking(purpose, labour, discount));

    private Task<HttpResponseMessage> Decide(TestAccount account, string quoteId, int versionNo, string decision,
        object? body = null) =>
        _client.Post(account, $"/api/v1/quotes/{quoteId}/versions/{versionNo}/{decision}", body ?? new { });

    private Task<HttpResponseMessage> Step(TestAccount account, string bookingId, string action, object? body = null) =>
        _client.Post(account, $"{Booking(bookingId)}/{action}", body ?? new { });

    private async Task ArriveAsync(TestCustomer customer, TestAccount worker, string bookingId)
    {
        await Step(worker, bookingId, "start-travel");
        var code = await Json(await _client.Get(customer.Account, Booking(bookingId) + "/otp/arrival"));
        var arrived = await Step(worker, bookingId, "verify-arrival",
            new { code = code.GetProperty("code").GetString() });
        Assert.Equal(HttpStatusCode.OK, arrived.StatusCode);
    }

    /// <summary>The customer chooses the worker's inspection offer and the worker accepts it.</summary>
    private async Task<string> InspectionBookingAsync(BookingTestWorld world, TestCustomer customer,
        TestProvider worker, string localTime = "10:00")
    {
        await SetInspectionFeeAsync(world, 500);
        var requestId = await _client.AskForQuotesAsync(world, customer);
        var start = SlotOn(world, 1, localTime);
        var offer = await Json(await _client.Post(worker.Account, JobRequest(requestId) + "/inspection-offers", new
        {
            termsText = "Fee covers a 1-hour inspection.",
            proposedSlotStartUtc = start.ToString("O"),
            proposedSlotEndUtc = start.AddHours(1).ToString("O"),
        }));
        var booked = await Json(await _client.Post(customer.Account,
            JobRequest(requestId) + $"/inspection-offers/{offer.GetProperty("offerId").GetString()}/select",
            new { paymentMethod = "Cash" }));
        var bookingId = booked.GetProperty("publicId").GetString()!;
        var accepted = await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { });
        Assert.True(accepted.StatusCode == HttpStatusCode.OK, await accepted.Content.ReadAsStringAsync());
        return bookingId;
    }

    /// <summary>An inspection job with a first price of 3700 waiting for the customer.</summary>
    private async Task<(string BookingId, string QuoteId)> PricedInspectionAsync(BookingTestWorld world,
        TestCustomer customer, TestProvider worker, string localTime = "10:00")
    {
        var bookingId = await InspectionBookingAsync(world, customer, worker, localTime);
        await ArriveAsync(customer, worker.Account, bookingId);
        await Step(worker.Account, bookingId, "start-inspection");
        var sent = await Json(await SendPrice(worker.Account, bookingId, "AfterInspection"));
        return (bookingId, sent.GetProperty("quote").GetProperty("quoteId").GetString()!);
    }

    /// <summary>An inspection job whose price of 3700 is approved and work has started.</summary>
    private async Task<string> WorkingInspectionJobAsync(BookingTestWorld world, TestCustomer customer,
        TestProvider worker)
    {
        var job = await PricedInspectionAsync(world, customer, worker);
        await Decide(customer.Account, job.QuoteId, 1, "approve");
        var started = await Step(worker.Account, job.BookingId, "start-work");
        Assert.Equal(HttpStatusCode.OK, started.StatusCode);
        return job.BookingId;
    }

    private async Task<string> StartingFromJobAsync(BookingTestWorld world, TestCustomer customer,
        TestProvider worker, string localTime = "10:00")
    {
        var bookingId = await _client.BookAsync(customer,
            world.Request(customer, worker, await world.TomorrowAsync(localTime)));
        await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { });
        await ArriveAsync(customer, worker.Account, bookingId);
        return bookingId;
    }

    private Task SetInspectionFeeAsync(BookingTestWorld world, decimal fee) =>
        _factory.WithDbAsync(async db =>
        {
            var service = await db.Set<Service>().SingleAsync(s => s.PublicId == world.Data.FixedService);
            service.InspectionFee = fee;
            await db.SaveChangesAsync();
        });

    private async Task<int> RunTimerAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<BookingTimers>()
            .CancelWithoutNewPriceAsync(CancellationToken.None);
    }

    private Task<Booking> StoredAsync(string bookingId) =>
        _factory.WithDbValueAsync(db => db.Set<Booking>().AsNoTracking()
            .SingleAsync(b => b.PublicId == Guid.Parse(bookingId)));

    private static List<string?> Statuses(JsonElement versions) =>
        versions.EnumerateArray().Select(v => v.GetProperty("status").GetString()).ToList();
}
