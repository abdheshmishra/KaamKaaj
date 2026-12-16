using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkerMarketplace.Application.Bookings;
using WorkerMarketplace.Application.Quotes;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Catalog;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Quotes;
using WorkerMarketplace.Infrastructure.Persistence;
using WorkerMarketplace.Tests.Bookings;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;
using static WorkerMarketplace.Tests.Bookings.BookingApi;
using static WorkerMarketplace.Tests.Quotes.QuoteApi;

namespace WorkerMarketplace.Tests.Quotes;

/// <summary>
/// Asking for quotes: who gets invited, prices and their versions, inspection offers, choosing one (which makes a
/// booking request) and getting the request back when that booking falls through. Real SQL Server, rolled back.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class QuoteRequestTests : IDisposable
{
    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public QuoteRequestTests()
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
    public async Task A_request_goes_to_at_most_five_providers_who_can_do_the_job()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var workers = new List<TestProvider>();
        for (var i = 0; i < 7; i++)
        {
            workers.Add(await world.WorkerAsync());
        }

        await world.Providers.ChangeRateAsync(workers[0].Provider, s => s.RateStatus = RateStatus.OutOfRange);
        var tooManyPhotos = Enumerable.Range(0, 6).Select(_ => Guid.NewGuid()).ToArray();

        var created = await _client.Post(customer.Account, JobRequestsUrl, Request(world, customer));
        var withSixPhotos = await _client.Post(customer.Account, JobRequestsUrl,
            new { serviceId = world.Data.FixedService, description = "Two bedroom walls have damp patches.",
                addressId = customer.AddressId, uploadIds = tooManyPhotos,
                preferredFromUtc = "2030-01-01T00:00:00Z", preferredToUtc = "2030-01-02T00:00:00Z" });

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var body = await Json(created);
        Assert.Equal(5, body.GetProperty("invitedCount").GetInt32());
        Assert.Equal("Open", body.GetProperty("status").GetString());
        var requestId = Guid.Parse(body.GetProperty("publicId").GetString()!);
        var invited = await _factory.WithDbValueAsync(db => db.Set<JobRequestRecipient>()
            .Where(r => db.Set<JobRequest>().Any(j => j.Id == r.JobRequestId && j.PublicId == requestId))
            .Select(r => r.ProviderId).ToListAsync());
        Assert.Equal(5, invited.Count);
        Assert.DoesNotContain(workers[0].Provider.Id, invited);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, withSixPhotos.StatusCode);
    }

    [DatabaseFact]
    public async Task Totals_come_from_the_server_and_a_sent_version_never_changes()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var requestId = await _client.AskForQuotesAsync(world, customer);
        var start = SlotOn(world, 1, "10:00");
        var withTotal = new
        {
            items = new[] { new { itemType = "Labour", description = "Paint", quantity = 1, unitPrice = 100 } },
            total = 5,
            proposedSlotStartUtc = start.ToString("O"),
            proposedSlotEndUtc = start.AddHours(1).ToString("O"),
        };

        var sentTotal = await _client.Post(worker.Account, JobRequest(requestId) + "/quotes", withTotal);
        var tooLong = await _client.Post(worker.Account, JobRequest(requestId) + "/quotes",
            Quote(start, validUntilUtc: DateTime.UtcNow.AddDays(31).ToString("O")));
        var noTime = await _client.Post(worker.Account, JobRequest(requestId) + "/quotes",
            new { items = new[] { new { itemType = "Labour", description = "Paint", quantity = 1, unitPrice = 1 } } });
        var first = await _client.Post(worker.Account, JobRequest(requestId) + "/quotes", Quote(start));
        var second = await _client.Post(worker.Account, JobRequest(requestId) + "/quotes", Quote(start));
        var v1 = await Json(first);
        var quoteId = v1.GetProperty("quoteId").GetString()!;
        var revised = await _client.Post(worker.Account, Versions(quoteId), Quote(start, discount: 0));
        var compared = await Json(await _client.Get(customer.Account, JobRequest(requestId) + "/quotes"));

        Assert.Equal(HttpStatusCode.BadRequest, sentTotal.StatusCode);
        Assert.Equal("VALIDITY_OUT_OF_RANGE", await Code(tooLong));
        Assert.Equal("REQUIRED", await FieldCode(noTime, "proposedSlotStartUtc"));
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(4800m, v1.GetProperty("subtotal").GetDecimal());
        Assert.Equal(4500m, v1.GetProperty("total").GetDecimal());
        Assert.Equal(3000m, v1.GetProperty("subtotalsByType").GetProperty("labour").GetDecimal());
        Assert.Equal("ALREADY_RESPONDED", await Code(second));
        Assert.Equal(HttpStatusCode.Created, revised.StatusCode);
        Assert.Equal(2, (await Json(revised)).GetProperty("quote").GetProperty("versionNo").GetInt32());

        var versions = compared.GetProperty("items")[0].GetProperty("versions");
        Assert.Equal("Superseded", versions[0].GetProperty("status").GetString());
        Assert.Equal(4500m, versions[0].GetProperty("total").GetDecimal());
        Assert.Equal(2, versions[0].GetProperty("items").GetArrayLength());
        Assert.Equal("Submitted", versions[1].GetProperty("status").GetString());
        Assert.Equal(4800m, versions[1].GetProperty("total").GetDecimal());

        // Last, because the refused change also ends the test's database transaction.
        var error = await Assert.ThrowsAnyAsync<Exception>(() => _factory.WithDbAsync(db =>
            db.Database.ExecuteSqlRawAsync("UPDATE bkg.QuoteVersions SET Discount = 0, Total = Subtotal")));
        Assert.Contains("append-only", error.Message + error.InnerException?.Message, StringComparison.Ordinal);
    }

    [DatabaseFact]
    public async Task Choosing_a_quote_books_its_time_and_sets_the_other_answers_aside()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var chosen = await world.WorkerAsync();
        var other = await world.WorkerAsync();
        var requestId = await _client.AskForQuotesAsync(world, customer);
        var start = SlotOn(world, 1, "10:00");
        var chosenQuote = await _client.QuoteAsync(chosen, requestId, Quote(start));
        var otherQuote = await _client.QuoteAsync(other, requestId, Quote(start.AddHours(3), discount: 0));

        var withSlot = await _client.Post(customer.Account, JobRequest(requestId) + $"/quotes/{chosenQuote}/select",
            new { versionNo = 1, paymentMethod = "Cash", slotStartUtc = start.ToString("O") });
        var selected = await _client.Post(customer.Account,
            JobRequest(requestId) + $"/quotes/{chosenQuote}/select", new { versionNo = 1, paymentMethod = "Cash" });
        var tooLate = await _client.Post(customer.Account,
            JobRequest(requestId) + $"/quotes/{otherQuote}/select", new { versionNo = 1, paymentMethod = "Cash" });
        var selectedBody = await Json(selected);
        var bookingId = selectedBody.GetProperty("publicId").GetString()!;
        var accepted = await Json(await _client.Post(chosen.Account, Booking(bookingId) + "/accept", new { }));
        var detail = await Json(await _client.Get(customer.Account, JobRequest(requestId)));

        Assert.Equal(HttpStatusCode.BadRequest, withSlot.StatusCode);
        Assert.Equal(HttpStatusCode.Created, selected.StatusCode);
        Assert.Equal("Quotation", selectedBody.GetProperty("bookingType").GetString());
        Assert.Equal("JOB_REQUEST_CLOSED", await Code(tooLate));
        Assert.Equal("QuotationApproved", accepted.GetProperty("status").GetString());
        Assert.Equal(["start-travel", "cancel"], Strings(accepted.GetProperty("allowedActions")));
        Assert.Equal("Booked", detail.GetProperty("status").GetString());
        Assert.Equal(bookingId, detail.GetProperty("bookedBookingId").GetString());
        Assert.Empty(detail.GetProperty("allowedActions").EnumerateArray());

        var stored = await _factory.WithDbValueAsync(async db => new
        {
            Booking = await db.Set<Booking>().SingleAsync(b => b.PublicId == Guid.Parse(bookingId)),
            Statuses = await VersionsOf(db, requestId).OrderBy(v => v.Id).Select(v => v.Status).ToListAsync(),
        });
        Assert.Equal(start, stored.Booking.SlotStart);
        Assert.Equal(start.AddHours(2), stored.Booking.SlotEnd);
        Assert.Equal(4500m, stored.Booking.EstimatedTotal);
        Assert.NotNull(stored.Booking.ApprovedQuoteVersionId);
        Assert.Equal([QuoteVersionStatus.Approved, QuoteVersionStatus.NotSelected], stored.Statuses);
    }

    [DatabaseFact]
    public async Task When_the_chosen_provider_declines_the_customer_gets_the_other_quotes_back()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var first = await world.WorkerAsync();
        var second = await world.WorkerAsync();
        var requestId = await _client.AskForQuotesAsync(world, customer);
        var start = SlotOn(world, 1, "10:00");
        var firstQuote = await _client.QuoteAsync(first, requestId, Quote(start));
        var secondQuote = await _client.QuoteAsync(second, requestId, Quote(start));
        var selected = await Json(await _client.Post(customer.Account,
            JobRequest(requestId) + $"/quotes/{firstQuote}/select", new { versionNo = 1, paymentMethod = "Cash" }));
        var bookingId = selected.GetProperty("publicId").GetString()!;

        var declined = await _client.Post(first.Account, Booking(bookingId) + "/reject",
            new { reasonCode = "not-available" });
        var reopened = await Json(await _client.Get(customer.Account, JobRequest(requestId)));
        var firstAgain = await _client.Post(customer.Account,
            JobRequest(requestId) + $"/quotes/{firstQuote}/select", new { versionNo = 1, paymentMethod = "Cash" });
        var secondChosen = await _client.Post(customer.Account,
            JobRequest(requestId) + $"/quotes/{secondQuote}/select", new { versionNo = 1, paymentMethod = "Cash" });

        Assert.Equal(HttpStatusCode.OK, declined.StatusCode);
        Assert.Equal("QuotesReceived", reopened.GetProperty("status").GetString());
        Assert.Equal(JsonNull, reopened.GetProperty("bookedBookingId").ValueKind);
        var quotes = reopened.GetProperty("quotes");
        Assert.Equal("NotSelected", quotes[0].GetProperty("status").GetString());
        Assert.Equal("Submitted", quotes[1].GetProperty("status").GetString());
        Assert.Equal("QUOTE_NOT_AVAILABLE", await Code(firstAgain));
        Assert.Equal(HttpStatusCode.Created, secondChosen.StatusCode);
    }

    [DatabaseFact]
    public async Task A_provider_can_offer_an_inspection_visit_for_the_services_fee()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var withdrawing = await world.WorkerAsync();
        var inspector = await world.WorkerAsync();
        await SetInspectionFeeAsync(world, 500);
        var requestId = await _client.AskForQuotesAsync(world, customer);
        var start = SlotOn(world, 1, "10:00");
        var offer = new
        {
            termsText = "Fee covers a 1-hour inspection.",
            proposedSlotStartUtc = start.ToString("O"),
            proposedSlotEndUtc = start.AddHours(1).ToString("O"),
        };

        var sentFee = await _client.Post(inspector.Account, JobRequest(requestId) + "/inspection-offers",
            new { offer.termsText, offer.proposedSlotStartUtc, offer.proposedSlotEndUtc, fee = 1 });
        var outsideWindow = await _client.Post(inspector.Account, JobRequest(requestId) + "/inspection-offers",
            new { offer.termsText, proposedSlotStartUtc = start.AddDays(5).ToString("O"),
                proposedSlotEndUtc = start.AddDays(5).AddHours(1).ToString("O") });
        var toWithdraw = await Json(await _client.Post(withdrawing.Account,
            JobRequest(requestId) + "/inspection-offers", offer));
        var withdrawnId = toWithdraw.GetProperty("offerId").GetString();
        var withdrawn = await _client.Post(withdrawing.Account,
            JobRequest(requestId) + $"/inspection-offers/{withdrawnId}/withdraw", new { });
        var selectWithdrawn = await _client.Post(customer.Account,
            JobRequest(requestId) + $"/inspection-offers/{withdrawnId}/select", new { paymentMethod = "Cash" });
        var offered = await Json(await _client.Post(inspector.Account,
            JobRequest(requestId) + "/inspection-offers", offer));
        var selected = await _client.Post(customer.Account,
            JobRequest(requestId) + $"/inspection-offers/{offered.GetProperty("offerId").GetString()}/select",
            new { paymentMethod = "Cash" });
        var selectedBody = await Json(selected);
        var bookingId = selectedBody.GetProperty("publicId").GetString()!;
        var accepted = await Json(await _client.Post(inspector.Account, Booking(bookingId) + "/accept", new { }));

        Assert.Equal(HttpStatusCode.BadRequest, sentFee.StatusCode);
        Assert.Equal("OUTSIDE_WINDOW", await FieldCode(outsideWindow, "proposedSlotStartUtc"));
        Assert.Equal(500m, toWithdraw.GetProperty("fee").GetDecimal());
        Assert.Equal("Withdrawn", (await Json(withdrawn)).GetProperty("status").GetString());
        Assert.Equal("OFFER_NOT_AVAILABLE", await Code(selectWithdrawn));
        Assert.Equal(HttpStatusCode.Created, selected.StatusCode);
        Assert.Equal("Inspection", selectedBody.GetProperty("bookingType").GetString());
        Assert.Equal("Accepted", accepted.GetProperty("status").GetString());
        var booking = await _factory.WithDbValueAsync(db =>
            db.Set<Booking>().SingleAsync(b => b.PublicId == Guid.Parse(bookingId)));
        Assert.Equal(500m, booking.InspectionFee);
        Assert.NotNull(booking.InspectionOfferId);
    }

    [DatabaseFact]
    public async Task Invited_providers_see_the_area_but_never_the_address_and_answer_once()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var requestId = await _client.AskForQuotesAsync(world, customer);
        var outsider = await world.WorkerAsync();

        var view = await _client.Get(worker.Account, ProviderView(requestId));
        var inbox = await Json(await _client.Get(worker.Account, ProviderJobs + "?view=inbox"));
        var notInvited = await _client.Get(outsider.Account, ProviderView(requestId));
        var declined = await _client.Post(worker.Account, JobRequest(requestId) + "/decline", new { });
        var declinedAgain = await _client.Post(worker.Account, JobRequest(requestId) + "/decline", new { });
        var customerView = await Json(await _client.Get(customer.Account, JobRequest(requestId)));

        Assert.Equal(HttpStatusCode.OK, view.StatusCode);
        var text = await view.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Jhamsikhel", text, StringComparison.Ordinal);
        Assert.DoesNotContain("phone", text, StringComparison.OrdinalIgnoreCase);
        var shown = await Json(view);
        Assert.Equal("Sita", shown.GetProperty("customer").GetProperty("firstName").GetString());
        Assert.Equal(["submit-quote", "decline"], Strings(shown.GetProperty("allowedActions")));
        Assert.Equal(requestId, inbox.GetProperty("jobRequests")[0].GetProperty("publicId").GetString());
        Assert.Equal(HttpStatusCode.NotFound, notInvited.StatusCode);
        Assert.Equal("Declined", (await Json(declined)).GetProperty("response").GetString());
        Assert.Equal("ALREADY_RESPONDED", await Code(declinedAgain));
        Assert.Equal(1, customerView.GetProperty("declinedCount").GetInt32());
        Assert.DoesNotContain("phone", customerView.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [DatabaseFact]
    public async Task A_cancelled_or_expired_request_takes_no_more_answers()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var cancelledId = await _client.AskForQuotesAsync(world, customer);
        var expiringId = await _client.AskForQuotesAsync(world, customer);
        var start = SlotOn(world, 1, "10:00");
        await _client.QuoteAsync(worker, expiringId, Quote(start));

        var cancelled = await _client.Post(customer.Account, JobRequest(cancelledId) + "/cancel", new { });
        var quoteOnCancelled = await _client.Post(worker.Account, JobRequest(cancelledId) + "/quotes", Quote(start));
        var cancelAsProvider = await _client.Post(worker.Account, JobRequest(expiringId) + "/cancel", new { });
        _factory.Clock.Advance(TimeSpan.FromDays(8));
        int expiredCount;
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            expiredCount = await scope.ServiceProvider.GetRequiredService<JobRequestTimers>()
                .ExpireRequestsAsync(default);
        }

        Assert.Equal("Cancelled", (await Json(cancelled)).GetProperty("status").GetString());
        Assert.Equal("JOB_REQUEST_CLOSED", await Code(quoteOnCancelled));
        Assert.Equal(HttpStatusCode.Forbidden, cancelAsProvider.StatusCode);
        // Other open requests already in the database may expire too; this test's one must be among them.
        Assert.True(expiredCount >= 1);
        var stored = await _factory.WithDbValueAsync(async db => new
        {
            Requests = await db.Set<JobRequest>()
                .Where(r => r.PublicId == Guid.Parse(cancelledId) || r.PublicId == Guid.Parse(expiringId))
                .OrderBy(r => r.Id).Select(r => r.Status).ToListAsync(),
            Version = await VersionsOf(db, cancelledId, expiringId).Select(v => v.Status).SingleAsync(),
        });
        Assert.Equal([JobRequestStatus.Cancelled, JobRequestStatus.Expired], stored.Requests);
        Assert.Equal(QuoteVersionStatus.Expired, stored.Version);
    }

    [DatabaseFact]
    public async Task A_company_quote_is_accepted_without_a_member_and_the_admin_picks_one_later()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var company = await world.CompanyAsync(freeMembers: 0);
        var member = await world.MemberAsync(company, "Bikash Gurung");
        var requestId = await _client.AskForQuotesAsync(world, customer);
        var start = SlotOn(world, 1, "10:00");
        var quoteId = await _client.QuoteAsync(company, requestId, Quote(start));
        var memberQuote = await _client.Post(member, JobRequest(requestId) + "/quotes", Quote(start));
        var selected = await Json(await _client.Post(customer.Account,
            JobRequest(requestId) + $"/quotes/{quoteId}/select", new { versionNo = 1, paymentMethod = "Cash" }));
        var bookingId = selected.GetProperty("publicId").GetString()!;

        var accepted = await Json(await _client.Post(company.Account, Booking(bookingId) + "/accept", new { }));
        var needsAction = await Json(await _client.Get(company.Account, CompanyJobs + "?view=needs-action"));
        var assigned = await Json(await _client.Post(company.Account, Booking(bookingId) + "/assign",
            new { memberUserId = member.PublicId }));
        var forMember = await Json(await _client.Get(member, ProviderJobs + "/" + bookingId));

        Assert.Equal(HttpStatusCode.Forbidden, memberQuote.StatusCode);
        Assert.Equal("QuotationApproved", accepted.GetProperty("status").GetString());
        Assert.Equal(["assign", "cancel"], Strings(accepted.GetProperty("allowedActions")));
        var item = needsAction.GetProperty("items")[0];
        Assert.Equal(bookingId, item.GetProperty("publicId").GetString());
        Assert.Equal("assign-member", item.GetProperty("needsAction").GetString());
        Assert.Equal("SelectedQuote", item.GetProperty("origin").GetString());
        Assert.Equal("QuotationApproved", assigned.GetProperty("status").GetString());
        Assert.Equal(["start-travel"], Strings(forMember.GetProperty("allowedActions")));
    }

    private const System.Text.Json.JsonValueKind JsonNull = System.Text.Json.JsonValueKind.Null;

    private Task SetInspectionFeeAsync(BookingTestWorld world, decimal fee) =>
        _factory.WithDbAsync(async db =>
        {
            var service = await db.Set<Service>().SingleAsync(s => s.PublicId == world.Data.FixedService);
            service.InspectionFee = fee;
            await db.SaveChangesAsync();
        });

    /// <summary>The quote versions sent for these requests only (the dev database keeps other rows).</summary>
    private static IQueryable<QuoteVersion> VersionsOf(AppDbContext db, params string[] requestIds)
    {
        var ids = requestIds.Select(Guid.Parse).ToList();
        return db.Set<QuoteVersion>().Where(v => db.Set<Quote>().Any(q => q.Id == v.QuoteId
            && db.Set<JobRequest>().Any(j => j.Id == q.JobRequestId && ids.Contains(j.PublicId))));
    }
}
