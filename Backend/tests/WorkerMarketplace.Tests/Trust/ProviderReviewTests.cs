using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Trust;
using WorkerMarketplace.Tests.Bookings;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;
using static WorkerMarketplace.Tests.Bookings.BookingApi;

namespace WorkerMarketplace.Tests.Trust;

/// <summary>
/// Reviews received (P-19, P-24): workers and company admins list their reviews and reply once to each; company
/// members see only their own jobs' reviews and can't reply; hidden reviews and replies are marked for the provider
/// and left out for members and the public. Real SQL Server, rolled back.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class ProviderReviewTests : IDisposable
{
    private const string Received = "/api/v1/provider/reviews";

    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public ProviderReviewTests()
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
    public async Task A_worker_sees_their_reviews_and_replies_once_in_public()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var other = await world.WorkerAsync();
        var first = await CompletedJobAsync(world, customer, worker.Account, worker, "10:00");
        var second = await CompletedJobAsync(world, customer, worker.Account, worker, "12:00");
        await WriteReview(customer.Account, first, new { rating = 4, comment = "On time and tidy." });
        await WriteReview(customer.Account, second, new { rating = 5 });

        var list = await Json(await _client.Get(worker.Account, Received));
        var reviewId = ItemFor(list, first).GetProperty("reviewId").GetString()!;
        var tooShort = await Reply(worker.Account, reviewId, new { body = " a " });
        var blank = await Reply(worker.Account, reviewId, new { body = "   " });
        var tooLong = await Reply(worker.Account, reviewId, new { body = new string('a', 501) });
        var byOther = await Reply(other.Account, reviewId, new { body = "Thanks!" });
        var byCustomer = await Reply(customer.Account, reviewId, new { body = "Thanks!" });
        var replied = await Reply(worker.Account, reviewId, new { body = "  Thank you, Sita!  " });
        var twice = await Reply(worker.Account, reviewId, new { body = "Thanks again!" });
        var after = await Json(await _client.Get(worker.Account, Received));
        var othersList = await Json(await _client.Get(other.Account, Received));
        var publicList = await Json(await _client.GetAsync($"/api/v1/providers/{worker.Provider.PublicId}/reviews"));
        var mine = await Json(await _client.Get(customer.Account, "/api/v1/me/reviews"));

        Assert.Equal("provider", list.GetProperty("scope").GetString());
        var summary = list.GetProperty("summary");
        Assert.Equal(2, summary.GetProperty("ratingCount").GetInt32());
        Assert.Equal(JsonValueKind.Null, summary.GetProperty("ratingAverage").ValueKind); // fewer than 3: "New"
        Assert.Equal(1, summary.GetProperty("distribution").GetProperty("5").GetInt32());
        Assert.Equal(1, summary.GetProperty("distribution").GetProperty("4").GetInt32());
        Assert.Equal(0, summary.GetProperty("distribution").GetProperty("1").GetInt32());
        var row = ItemFor(list, first);
        Assert.Equal(4, row.GetProperty("rating").GetInt32());
        Assert.Equal("On time and tidy.", row.GetProperty("comment").GetString());
        Assert.Equal("Sita", row.GetProperty("customerFirstName").GetString());
        Assert.Equal(JsonValueKind.Null, row.GetProperty("member").ValueKind);
        Assert.False(row.GetProperty("isHidden").GetBoolean());
        Assert.Equal(["reply"], Strings(row.GetProperty("allowedActions")));
        Assert.False(string.IsNullOrEmpty(row.GetProperty("bookingNumber").GetString()));

        Assert.Equal("LENGTH", await FieldCode(tooShort, "body"));
        Assert.Equal("REQUIRED", await FieldCode(blank, "body"));
        Assert.Equal("LENGTH", await FieldCode(tooLong, "body"));
        Assert.Equal(HttpStatusCode.NotFound, byOther.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, byCustomer.StatusCode);
        Assert.Equal(HttpStatusCode.Created, replied.StatusCode);
        Assert.Equal("Thank you, Sita!", (await Json(replied)).GetProperty("body").GetString());
        Assert.Equal(HttpStatusCode.Conflict, twice.StatusCode);
        Assert.Equal("REPLY_EXISTS", await Code(twice));

        var answered = ItemFor(after, first);
        Assert.Empty(answered.GetProperty("allowedActions").EnumerateArray());
        Assert.Equal("Thank you, Sita!", answered.GetProperty("reply").GetProperty("body").GetString());
        Assert.False(answered.GetProperty("reply").GetProperty("isHidden").GetBoolean());
        Assert.Equal(["reply"], Strings(ItemFor(after, second).GetProperty("allowedActions")));
        Assert.DoesNotContain(othersList.GetProperty("items").EnumerateArray(),
            r => r.GetProperty("reviewId").GetString() == reviewId);
        Assert.Contains(publicList.GetProperty("items").EnumerateArray(),
            r => r.GetProperty("reply").ValueKind == JsonValueKind.Object
                 && r.GetProperty("reply").GetProperty("body").GetString() == "Thank you, Sita!");
        Assert.Contains(mine.GetProperty("items").EnumerateArray(),
            r => r.GetProperty("reply").ValueKind == JsonValueKind.Object);
    }

    [DatabaseFact]
    public async Task A_company_admin_sees_who_did_each_job_and_members_see_only_their_own()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var company = await world.CompanyAsync(freeMembers: 0);
        var bikash = await world.MemberAsync(company, "Bikash Rai");
        var sunita = await world.MemberAsync(company, "Sunita Lama");
        var otherCompany = await world.CompanyAsync(freeMembers: 0);
        var byBikash = await CompanyJobAsync(world, customer, company, bikash, "10:00");
        var bySunita = await CompanyJobAsync(world, customer, company, sunita, "12:00");
        var hiddenOne = await CompanyJobAsync(world, customer, company, bikash, "14:00");
        await WriteReview(customer.Account, byBikash, new { rating = 5, comment = "Very careful work." });
        await WriteReview(customer.Account, bySunita, new { rating = 3, comment = "Fine." });
        await WriteReview(customer.Account, hiddenOne, new { rating = 1, comment = "Rude words here." });
        await HideReviewAsync(hiddenOne);

        var adminList = await Json(await _client.Get(company.Account, Received));
        var bikashReview = ItemFor(adminList, byBikash).GetProperty("reviewId").GetString()!;
        var hiddenReview = ItemFor(adminList, hiddenOne).GetProperty("reviewId").GetString()!;
        var memberReply = await Reply(bikash, bikashReview, new { body = "Thank you!" });
        var otherCompanyReply = await Reply(otherCompany.Account, bikashReview, new { body = "Thank you!" });
        var hiddenReply = await Reply(company.Account, hiddenReview, new { body = "Sorry to hear that." });
        var adminReply = await Reply(company.Account, bikashReview, new { body = "Thank you from the team!" });
        await HideReplyAsync(byBikash);
        var adminAfter = await Json(await _client.Get(company.Account, Received));
        var bikashList = await Json(await _client.Get(bikash, Received));
        var otherList = await Json(await _client.Get(otherCompany.Account, Received));
        var publicList = await Json(await _client.GetAsync($"/api/v1/providers/{company.Provider.PublicId}/reviews"));
        var doneJob = await Json(await _client.Get(company.Account, $"/api/v1/company/jobs/{byBikash}"));

        // A completed job still names the member who did it (their assignment ended when the job was completed).
        Assert.Equal("Completed", doneJob.GetProperty("status").GetString());
        Assert.Equal("Bikash", doneJob.GetProperty("member").GetProperty("firstName").GetString());
        Assert.Equal("company", adminList.GetProperty("scope").GetString());
        Assert.Equal(3, adminList.GetProperty("items").GetArrayLength());
        Assert.Equal("Bikash", ItemFor(adminList, byBikash).GetProperty("member").GetProperty("firstName").GetString());
        Assert.Equal("Sunita", ItemFor(adminList, bySunita).GetProperty("member").GetProperty("firstName").GetString());
        var hidden = ItemFor(adminList, hiddenOne);
        Assert.True(hidden.GetProperty("isHidden").GetBoolean());
        Assert.Equal(JsonValueKind.Null, hidden.GetProperty("comment").ValueKind);
        Assert.Empty(hidden.GetProperty("allowedActions").EnumerateArray());
        Assert.Equal(2, adminList.GetProperty("summary").GetProperty("ratingCount").GetInt32()); // hidden not counted
        Assert.Equal(0, adminList.GetProperty("summary").GetProperty("distribution").GetProperty("1").GetInt32());

        Assert.Equal(HttpStatusCode.Forbidden, memberReply.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherCompanyReply.StatusCode);
        Assert.Equal("REPLY_NOT_ALLOWED", await Code(hiddenReply));
        Assert.Equal(HttpStatusCode.Created, adminReply.StatusCode);

        var hiddenAnswer = ItemFor(adminAfter, byBikash).GetProperty("reply");
        Assert.True(hiddenAnswer.GetProperty("isHidden").GetBoolean());
        Assert.Empty(ItemFor(adminAfter, byBikash).GetProperty("allowedActions").EnumerateArray());

        // The member: own visible reviews only, no reply action, no hidden reply, figures for own jobs.
        Assert.Equal("member", bikashList.GetProperty("scope").GetString());
        var bikashRow = Assert.Single(bikashList.GetProperty("items").EnumerateArray());
        Assert.Equal(byBikash, bikashRow.GetProperty("bookingId").GetString());
        Assert.Equal(JsonValueKind.Null, bikashRow.GetProperty("member").ValueKind);
        Assert.Equal(JsonValueKind.Null, bikashRow.GetProperty("reply").ValueKind);
        Assert.Empty(bikashRow.GetProperty("allowedActions").EnumerateArray());
        Assert.Equal(1, bikashList.GetProperty("summary").GetProperty("ratingCount").GetInt32());
        Assert.Equal("Kathmandu Fixers", bikashList.GetProperty("providerName").GetString());

        Assert.Empty(otherList.GetProperty("items").EnumerateArray());
        Assert.DoesNotContain(publicList.GetProperty("items").EnumerateArray(),
            r => r.GetProperty("reply").ValueKind == JsonValueKind.Object);
    }

    [DatabaseFact]
    public async Task Customers_and_signed_out_people_cannot_list_reviews_received()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();

        var asCustomer = await _client.Get(customer.Account, Received);
        var signedOut = await _client.GetAsync(Received);

        Assert.Equal(HttpStatusCode.Forbidden, asCustomer.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, signedOut.StatusCode);
    }

    // ---------- helpers ----------

    private static JsonElement ItemFor(JsonElement list, string bookingId) =>
        list.GetProperty("items").EnumerateArray().Single(r => r.GetProperty("bookingId").GetString() == bookingId);

    private Task<HttpResponseMessage> WriteReview(TestAccount account, string bookingId, object body) =>
        _client.Post(account, Booking(bookingId) + "/review", body);

    private Task<HttpResponseMessage> Reply(TestAccount account, string reviewId, object body) =>
        _client.Post(account, $"{Received}/{reviewId}/reply", body);

    private async Task<string> CodeAsync(TestCustomer customer, string bookingId, string purpose)
    {
        var view = await Json(await _client.Get(customer.Account, $"{Booking(bookingId)}/otp/{purpose}"));
        return view.GetProperty("code").GetString() ?? throw new InvalidOperationException("No code: " + view);
    }

    /// <summary>A fixed-price job tomorrow at the given time, done and confirmed by the customer.</summary>
    private async Task<string> CompletedJobAsync(BookingTestWorld world, TestCustomer customer, TestAccount doer,
        TestProvider provider, string time)
    {
        var bookingId = await _client.BookAsync(customer,
            world.Request(customer, provider, await world.TomorrowAsync(time)));
        await _client.Post(provider.Account, Booking(bookingId) + "/accept", new { });
        await WorkUntilCompletedAsync(customer, doer, bookingId);
        return bookingId;
    }

    /// <summary>A company job given to this member and done by them.</summary>
    private async Task<string> CompanyJobAsync(BookingTestWorld world, TestCustomer customer, TestProvider company,
        TestAccount member, string time)
    {
        var bookingId = await _client.BookAsync(customer,
            world.Request(customer, company, await world.TomorrowAsync(time), expectedTotal: 700));
        await _client.Post(company.Account, Booking(bookingId) + "/accept", new { });
        await _client.Post(company.Account, Booking(bookingId) + "/assign", new { memberUserId = member.PublicId });
        await WorkUntilCompletedAsync(customer, member, bookingId);
        return bookingId;
    }

    private async Task WorkUntilCompletedAsync(TestCustomer customer, TestAccount worker, string bookingId)
    {
        await _client.Post(worker, Booking(bookingId) + "/start-travel", new { });
        await _client.Post(worker, Booking(bookingId) + "/verify-arrival",
            new { code = await CodeAsync(customer, bookingId, "arrival") });
        await _client.Post(worker, Booking(bookingId) + "/start-work", new { });
        await _client.Post(worker, Booking(bookingId) + "/submit-work", new { notes = "Fixed the leaking tap." });
        var completed = await _client.Post(worker, Booking(bookingId) + "/verify-completion",
            new { code = await CodeAsync(customer, bookingId, "completion") });
        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
    }

    private Task HideReviewAsync(string bookingId) =>
        _factory.WithDbAsync(async db =>
        {
            var id = await BookingIdAsync(db, bookingId);
            var review = await db.Set<Review>().SingleAsync(r => r.BookingId == id);
            review.HiddenAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
        });

    private Task HideReplyAsync(string bookingId) =>
        _factory.WithDbAsync(async db =>
        {
            var id = await BookingIdAsync(db, bookingId);
            var reviewId = await db.Set<Review>().Where(r => r.BookingId == id).Select(r => r.Id).SingleAsync();
            var reply = await db.Set<ReviewReply>().SingleAsync(r => r.ReviewId == reviewId);
            reply.HiddenAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
        });

    private static Task<long> BookingIdAsync(Microsoft.EntityFrameworkCore.DbContext db, string bookingId) =>
        db.Set<Booking>().Where(b => b.PublicId == Guid.Parse(bookingId)).Select(b => b.Id).SingleAsync();
}
