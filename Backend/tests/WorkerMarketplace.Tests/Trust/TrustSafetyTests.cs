using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkerMarketplace.Application.Trust;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Communication;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Operations;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Trust;
using WorkerMarketplace.Tests.Bookings;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;
using static WorkerMarketplace.Tests.Bookings.BookingApi;

namespace WorkerMarketplace.Tests.Trust;

/// <summary>
/// Trust and safety (§10, step 10.4): fraud flags (manual, notes, close, the automatic rules — which only flag) and
/// review moderation (hide / show reviews and replies, rating recalculated). Real SQL Server, rolled back.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class TrustSafetyTests : IDisposable
{
    private const string Flags = "/api/v1/admin/fraud-flags";
    private const string Reviews = "/api/v1/admin/reviews";
    private static readonly object Reason = new { text = "Customer reports the provider asked for cash outside the app." };

    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;
    private BookingTestWorld? _world;

    public TrustSafetyTests()
    {
        _factory = new AuthApiFactory(DatabaseFactAttribute.ConnectionString ?? "Data Source=(none)");
        _client = _factory.CreateHttpsClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    // ---------- fraud flags ----------

    [DatabaseFact]
    public async Task A_manual_flag_is_listed_noted_and_closed_without_touching_the_account()
    {
        var world = await WorldAsync();
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var admin = await TestAccounts.StaffAsync(_factory, "fraud.manage");
        var noPermission = await TestAccounts.StaffAsync(_factory, "users.view");

        var noTarget = await _client.Post(admin, Flags, new { flagType = "off-platform-payment", severity = "Medium", reason = Reason });
        var unknown = await _client.Post(admin, Flags, new { subjectUserId = Guid.NewGuid(), flagType = "off-platform-payment", severity = "Medium", reason = Reason });
        var badType = await _client.Post(admin, Flags, new { subjectUserId = customer.Account.PublicId, flagType = "Off Platform", severity = "Medium", reason = Reason });
        var forbidden = await _client.Post(noPermission, Flags, new { subjectUserId = customer.Account.PublicId, flagType = "off-platform-payment", severity = "Medium", reason = Reason });
        var created = await _client.Post(admin, Flags, new
        {
            providerId = worker.Provider.PublicId, flagType = "off-platform-payment", severity = "High", reason = Reason,
        });
        var createdBody = await Json(created);
        var flagId = createdBody.GetProperty("flagPublicId").GetGuid();
        var list = await Json(await _client.Get(admin, $"{Flags}?status=Open&targetType=Provider&pageSize=100"));
        var empty = await _client.Post(admin, $"{Flags}/{flagId}/notes", new { body = "  " });
        var noted = await _client.Post(admin, $"{Flags}/{flagId}/notes", new { body = "Two more customers said the same." });
        var etag = await ETagAsync(admin, $"{Flags}/{flagId}");
        var stale = await Close(admin, flagId, "Actioned", "\"AAAAAAAAAAA=\"");
        var closed = await Close(admin, flagId, "Dismissed", etag);
        var twice = await Close(admin, flagId, "Dismissed", await ETagAsync(admin, $"{Flags}/{flagId}"));
        var noteAfter = await _client.Post(admin, $"{Flags}/{flagId}/notes", new { body = "Too late." });
        var detail = await Json(await _client.Get(admin, $"{Flags}/{flagId}"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, noTarget.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badType.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal("Admin", createdBody.GetProperty("source").GetString());
        var item = list.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("flagPublicId").GetGuid() == flagId);
        Assert.Equal("Provider", item.GetProperty("target").GetProperty("type").GetString());
        Assert.True(list.GetProperty("openCount").GetInt32() >= 1);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, empty.StatusCode);
        Assert.Equal(HttpStatusCode.Created, noted.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal("Dismissed", (await Json(closed)).GetProperty("status").GetString());
        Assert.Equal("ALREADY_IN_STATE", await Code(twice));
        Assert.Equal("FLAG_CLOSED", await Code(noteAfter));
        Assert.Equal("Two more customers said the same.", detail.GetProperty("notes")[0].GetProperty("body").GetString());
        Assert.Equal(["fraud-flag.create", "fraud-flag.note", "fraud-flag.close"],
            detail.GetProperty("history").EnumerateArray().Select(h => h.GetProperty("action").GetString()!).ToArray());
        Assert.Equal("Approved", detail.GetProperty("targetAccountStatus").GetString());
        // Nobody is told and nothing changes on the provider.
        var provider = await _factory.WithDbValueAsync(db => db.Set<Provider>().AsNoTracking().SingleAsync(p => p.Id == worker.Provider.Id));
        Assert.Equal(ProviderStatus.Approved, provider.Status);
        Assert.False(await _factory.WithDbValueAsync(db => db.Set<Notification>().AsNoTracking()
            .AnyAsync(n => n.UserId == worker.Account.UserId && n.Type.Contains("flag"))));
    }

    [DatabaseFact]
    public async Task Three_customer_cancellations_in_a_week_raise_one_rule_flag_with_the_bookings_as_evidence()
    {
        var world = await WorldAsync();
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var two = new List<string>();
        foreach (var time in new[] { "09:00", "11:00", "13:00" })
        {
            two.Add(await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync(time))));
        }

        await CancelByCustomerAsync(two[0]);
        await CancelByCustomerAsync(two[1]);
        await RunRulesAsync();
        var none = await RuleFlagsAsync(customer.Account.UserId, FraudRules.ManyCancellations);
        await CancelByCustomerAsync(two[2]);
        await RunRulesAsync();
        await RunRulesAsync();
        var flags = await RuleFlagsAsync(customer.Account.UserId, FraudRules.ManyCancellations);
        var admin = await TestAccounts.StaffAsync(_factory, "fraud.manage");
        var flag = Assert.Single(flags);
        var detail = await Json(await _client.Get(admin, $"{Flags}/{flag.PublicId}"));

        Assert.Empty(none);
        Assert.Equal(FraudFlagSeverity.Medium, flag.Severity);
        Assert.Equal(FraudFlagSource.Rule, flag.Source);
        Assert.Equal(3, detail.GetProperty("evidence").EnumerateArray().Count(e => e.GetProperty("kind").GetString() == "cancellation"));
        Assert.Equal("User", detail.GetProperty("targets")[0].GetProperty("type").GetString());
        var user = await _factory.WithDbValueAsync(db => db.Set<User>().AsNoTracking().SingleAsync(u => u.Id == customer.Account.UserId));
        Assert.Equal(UserStatus.Active, user.Status);

        // After the flag is closed, the same old cancellations don't raise it again.
        await Close(admin, flag.PublicId, "Dismissed", await ETagAsync(admin, $"{Flags}/{flag.PublicId}"));
        await RunRulesAsync();
        Assert.Single(await RuleFlagsAsync(customer.Account.UserId, FraudRules.ManyCancellations));
    }

    [DatabaseFact]
    public async Task Two_cash_mismatches_flag_the_provider_and_ten_wrong_codes_flag_the_person()
    {
        var world = await WorldAsync();
        var worker = await world.WorkerAsync();
        foreach (var time in new[] { "10:00", "14:00" })
        {
            var customer = await world.CustomerAsync();
            var bookingId = await SubmittedCashJobAsync(world, customer, worker, time);
            await _client.Post(worker.Account, Booking(bookingId) + "/cash/record", new { purpose = "BookingPayment", amount = 600 });
            await _client.Post(customer.Account, Booking(bookingId) + "/confirm-completion", new { });
            var confirmed = await Json(await _client.Post(customer.Account, Booking(bookingId) + "/cash/confirm",
                new { purpose = "BookingPayment", amount = 500 }));
            Assert.Equal("CashMismatch", confirmed.GetProperty("status").GetString());
        }

        var person = await world.CustomerAsync();
        await _factory.WithDbAsync(async db =>
        {
            for (var i = 0; i < 2; i++)
            {
                db.Add(new OtpRequest
                {
                    PhoneNumber = "+9779800000098", UserId = person.Account.UserId, Purpose = OtpPurpose.Login,
                    CodeHash = new byte[32], ExpiresAt = _factory.Clock.UtcNow.UtcDateTime.AddMinutes(5), AttemptCount = 5,
                });
            }

            await db.SaveChangesAsync();
        });
        var admin = await TestAccounts.StaffAsync(_factory, "fraud.manage");

        await RunRulesAsync();
        var mismatch = Assert.Single(await _factory.WithDbValueAsync(db => db.Set<FraudFlag>().AsNoTracking()
            .Where(f => f.ProviderId == worker.Provider.Id && f.FlagType == FraudRules.CashMismatch).ToListAsync()));
        var otp = Assert.Single(await RuleFlagsAsync(person.Account.UserId, FraudRules.OtpFailures));
        var detail = await Json(await _client.Get(admin, $"{Flags}/{mismatch.PublicId}"));
        var list = await Json(await _client.Get(admin, $"{Flags}?source=Rule&flagType=cash-mismatch&pageSize=100"));

        Assert.Equal(FraudFlagSeverity.High, mismatch.Severity);
        Assert.Equal(FraudFlagSeverity.Low, otp.Severity);
        Assert.Equal(2, detail.GetProperty("evidence").EnumerateArray().Count(e => e.GetProperty("kind").GetString() == "cash-mismatch"));
        Assert.Contains(list.GetProperty("items").EnumerateArray(), i => i.GetProperty("flagPublicId").GetGuid() == mismatch.PublicId);
        Assert.Equal(ProviderStatus.Approved, await _factory.WithDbValueAsync(db => db.Set<Provider>().AsNoTracking()
            .Where(p => p.Id == worker.Provider.Id).Select(p => p.Status).SingleAsync()));
    }

    // ---------- review moderation ----------

    [DatabaseFact]
    public async Task Hiding_a_review_takes_it_out_of_the_rating_and_showing_it_brings_it_back()
    {
        var world = await WorldAsync();
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var good = await CompletedJobAsync(world, customer, worker, "09:00");
        var bad = await CompletedJobAsync(world, customer, worker, "11:00");
        var third = await CompletedJobAsync(world, customer, worker, "13:00");
        await _client.Post(customer.Account, Booking(good) + "/review", new { rating = 5, comment = "Great work." });
        await _client.Post(customer.Account, Booking(third) + "/review", new { rating = 5 });
        await _client.Post(customer.Account, Booking(bad) + "/review", new { rating = 1, comment = "Lives at Ward 4 house 12, rude man." });
        var admin = await TestAccounts.StaffAsync(_factory, "reviews.moderate");
        var flagger = await TestAccounts.StaffAsync(_factory, "fraud.manage");
        var number = await _factory.WithDbValueAsync(db => db.Set<Booking>().AsNoTracking()
            .Where(b => b.PublicId == Guid.Parse(bad)).Select(b => b.BookingNumber).SingleAsync());

        var search = await Json(await _client.SendAsync(admin, HttpMethod.Post, $"{Reviews}/search", new { q = "Ward 4" }));
        var byNumber = await Json(await _client.SendAsync(admin, HttpMethod.Post, $"{Reviews}/search", new { q = number }));
        var shortQ = await _client.SendAsync(admin, HttpMethod.Post, $"{Reviews}/search", new { q = "W" });
        var reviewId = search.GetProperty("items")[0].GetProperty("reviewPublicId").GetGuid();
        var forbidden = await _client.Get(flagger, $"{Reviews}/{reviewId}");
        var etag = await ETagAsync(admin, $"{Reviews}/{reviewId}");
        var noCode = await Act(admin, reviewId, "hide", new { reason = new { text = "Comment has a home address in it." } }, etag);
        var badCode = await Act(admin, reviewId, "hide", new { reason = new { code = "made-up", text = "Comment has a home address in it." } }, etag);
        var stale = await Act(admin, reviewId, "hide", new { reason = new { code = "personal-information", text = "Comment has a home address in it." } }, "abc");
        var hidden = await Act(admin, reviewId, "hide", new { reason = new { code = "personal-information", text = "Comment has a home address in it." } }, etag);
        var hiddenBody = await Json(hidden);
        var twice = await Act(admin, reviewId, "hide", new { reason = new { code = "personal-information", text = "Comment has a home address in it." } },
            await ETagAsync(admin, $"{Reviews}/{reviewId}"));
        var hiddenList = await Json(await _client.Get(admin, $"{Reviews}?status=Hidden&providerId={worker.Provider.PublicId}"));
        var publicList = await Json(await _client.GetAsync($"/api/v1/providers/{worker.Provider.PublicId}/reviews"));
        var shown = await Json(await Act(admin, reviewId, "unhide", new { reason = new { text = "The address was a public shop address." } },
            await ETagAsync(admin, $"{Reviews}/{reviewId}")));
        var detail = await Json(await _client.Get(admin, $"{Reviews}/{reviewId}"));

        Assert.Single(search.GetProperty("items").EnumerateArray());
        Assert.Equal(reviewId, byNumber.GetProperty("items")[0].GetProperty("reviewPublicId").GetGuid());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, shortQ.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, noCode.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badCode.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal(HttpStatusCode.OK, hidden.StatusCode);
        Assert.Equal("Hidden", hiddenBody.GetProperty("status").GetString());
        Assert.Equal(5m, hiddenBody.GetProperty("providerRating").GetProperty("average").GetDecimal());
        Assert.Equal(2, hiddenBody.GetProperty("providerRating").GetProperty("count").GetInt32());
        Assert.Equal("ALREADY_IN_STATE", await Code(twice));
        Assert.Equal([reviewId], hiddenList.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("reviewPublicId").GetGuid()).ToArray());
        Assert.DoesNotContain(publicList.GetProperty("items").EnumerateArray(), r => r.GetProperty("rating").GetInt32() == 1);
        Assert.Equal(3, shown.GetProperty("providerRating").GetProperty("count").GetInt32());
        Assert.Equal(3.67m, shown.GetProperty("providerRating").GetProperty("average").GetDecimal());
        Assert.Equal("Lives at Ward 4 house 12, rude man.", detail.GetProperty("comment").GetString()); // text unchanged
        var history = detail.GetProperty("moderationHistory");
        Assert.Equal(["review.hide", "review.unhide"], history.EnumerateArray().Select(h => h.GetProperty("action").GetString()!).ToArray());
        Assert.Equal("Contains personal information", history[0].GetProperty("reason").GetString());
    }

    [DatabaseFact]
    public async Task A_provider_reply_can_be_hidden_and_shown_again()
    {
        var world = await WorldAsync();
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await CompletedJobAsync(world, customer, worker, "10:00");
        var other = await CompletedJobAsync(world, customer, worker, "12:00");
        await _client.Post(customer.Account, Booking(bookingId) + "/review", new { rating = 2, comment = "Late." });
        await _client.Post(customer.Account, Booking(other) + "/review", new { rating = 4 });
        var received = await Json(await _client.Get(worker.Account, "/api/v1/provider/reviews"));
        var receivedId = received.GetProperty("items").EnumerateArray()
            .Single(r => r.GetProperty("bookingId").GetString() == bookingId).GetProperty("reviewId").GetString();
        await _client.Post(worker.Account, $"/api/v1/provider/reviews/{receivedId}/reply", new { body = "You were not home, liar." });
        var admin = await TestAccounts.StaffAsync(_factory, "reviews.moderate");
        var reviewId = Guid.Parse(receivedId!);
        var otherId = await _factory.WithDbValueAsync(db => db.Set<Review>().AsNoTracking()
            .Where(r => db.Set<Booking>().Any(b => b.Id == r.BookingId && b.PublicId == Guid.Parse(other)))
            .Select(r => r.PublicId).SingleAsync());

        var noReply = await Act(admin, otherId, "reply/hide", new { reason = new { code = "abusive-language", text = "Reply insults the customer." } },
            await ETagAsync(admin, $"{Reviews}/{otherId}"));
        var hidden = await Act(admin, reviewId, "reply/hide", new { reason = new { code = "abusive-language", text = "Reply insults the customer." } },
            await ETagAsync(admin, $"{Reviews}/{reviewId}"));
        var withReply = await Json(await _client.Get(admin, $"{Reviews}?replyStatus=Hidden&providerId={worker.Provider.PublicId}"));
        var publicList = await Json(await _client.GetAsync($"/api/v1/providers/{worker.Provider.PublicId}/reviews"));
        var shown = await Act(admin, reviewId, "reply/unhide", new { reason = new { text = "On reflection the reply is fair enough." } },
            await ETagAsync(admin, $"{Reviews}/{reviewId}"));
        var again = await Act(admin, reviewId, "reply/unhide", new { reason = new { text = "On reflection the reply is fair enough." } },
            await ETagAsync(admin, $"{Reviews}/{reviewId}"));

        Assert.Equal("REPLY_NOT_FOUND", await Code(noReply));
        Assert.Equal("Hidden", (await Json(hidden)).GetProperty("replyStatus").GetString());
        Assert.Equal("Hidden", withReply.GetProperty("items")[0].GetProperty("reply").GetProperty("status").GetString());
        var item = publicList.GetProperty("items").EnumerateArray().Single(r => r.GetProperty("rating").GetInt32() == 2);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("reply").ValueKind);
        Assert.Equal("Visible", (await Json(shown)).GetProperty("replyStatus").GetString());
        Assert.Equal("ALREADY_IN_STATE", await Code(again));
    }

    // ---------- helpers ----------

    private async Task<BookingTestWorld> WorldAsync()
    {
        if (_world is null)
        {
            _world = await BookingTestWorld.CreateAsync(_factory);
            await _world.SetCommissionAsync(10);
        }

        return _world;
    }

    private Task<HttpResponseMessage> Close(TestAccount admin, Guid flagId, string outcome, string etag) =>
        _client.SendAsync(admin, HttpMethod.Post, $"{Flags}/{flagId}/close",
            new { outcome, reason = new { text = "Checked with the customer; nothing more to do." } }, idempotencyKey: true,
            ifMatch: etag.Trim('"'));

    private Task<HttpResponseMessage> Act(TestAccount admin, Guid reviewId, string action, object body, string etag) =>
        _client.SendAsync(admin, HttpMethod.Post, $"{Reviews}/{reviewId}/{action}", body, idempotencyKey: true, ifMatch: etag);

    private async Task<string> ETagAsync(TestAccount admin, string url) =>
        (await _client.Get(admin, url)).Headers.ETag!.Tag.Trim('"');

    private async Task RunRulesAsync()
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<FraudRules>().RunAsync(CancellationToken.None);
    }

    private Task<List<FraudFlag>> RuleFlagsAsync(long userId, string type) =>
        _factory.WithDbValueAsync(db => db.Set<FraudFlag>().AsNoTracking()
            .Where(f => f.SubjectUserId == userId && f.FlagType == type && f.Source == FraudFlagSource.Rule).ToListAsync());

    private Task CancelByCustomerAsync(string bookingId) =>
        _factory.WithDbAsync(async db =>
        {
            var booking = await db.Set<Booking>().SingleAsync(b => b.PublicId == Guid.Parse(bookingId));
            booking.Status = BookingStatus.Cancelled;
            booking.CancelledAt = _factory.Clock.UtcNow.UtcDateTime;
            booking.CancelledByRole = ActorRoles.Customer;
            booking.CancelledByUserId = booking.CustomerUserId;
            booking.CancelReasonCodeId = await db.Set<ReasonCode>()
                .Where(r => r.ListCode == ReasonLists.CustomerCancel).Select(r => r.Id).FirstAsync();
            await db.SaveChangesAsync();
        });

    private async Task<string> SubmittedCashJobAsync(BookingTestWorld world, TestCustomer customer, TestProvider worker, string time)
    {
        var request = JsonSerializer.SerializeToElement(world.Request(customer, worker, await world.TomorrowAsync(time)));
        var body = JsonSerializer.Deserialize<Dictionary<string, object?>>(request.GetRawText())!;
        body["paymentMethod"] = "Cash";
        var bookingId = await _client.BookAsync(customer, body);
        Assert.Equal(HttpStatusCode.OK, (await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { })).StatusCode);
        await _client.Post(worker.Account, Booking(bookingId) + "/start-travel", new { });
        await _client.Post(worker.Account, Booking(bookingId) + "/verify-arrival", new { code = await CodeAsync(customer, bookingId, "arrival") });
        await _client.Post(worker.Account, Booking(bookingId) + "/start-work", new { });
        Assert.Equal(HttpStatusCode.OK, (await _client.Post(worker.Account, Booking(bookingId) + "/submit-work", new { notes = "Fixed the tap." })).StatusCode);
        return bookingId;
    }

    private async Task<string> CompletedJobAsync(BookingTestWorld world, TestCustomer customer, TestProvider worker, string time)
    {
        var bookingId = await SubmittedCashJobAsync(world, customer, worker, time);
        var completed = await _client.Post(worker.Account, Booking(bookingId) + "/verify-completion",
            new { code = await CodeAsync(customer, bookingId, "completion") });
        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
        return bookingId;
    }

    private async Task<string> CodeAsync(TestCustomer customer, string bookingId, string purpose) =>
        (await Json(await _client.Get(customer.Account, $"{Booking(bookingId)}/otp/{purpose}"))).GetProperty("code").GetString()!;
}
