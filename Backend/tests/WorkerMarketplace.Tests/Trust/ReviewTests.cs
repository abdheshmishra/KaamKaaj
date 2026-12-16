using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Trust;
using WorkerMarketplace.Tests.Bookings;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Identity;
using static WorkerMarketplace.Tests.Bookings.BookingApi;

namespace WorkerMarketplace.Tests.Trust;

/// <summary>
/// Reviews: one per completed job, within 14 days, never changed; the provider's rating follows them; customers see
/// what they wrote and what is still waiting; everyone sees a provider's visible reviews. Real SQL Server, rolled back.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class ReviewTests : IDisposable
{
    private const string MyReviews = "/api/v1/me/reviews";
    private const string Pending = MyReviews + "/pending";

    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public ReviewTests()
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
    public async Task A_completed_job_is_reviewed_once_and_the_rating_follows_the_reviews()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var first = await CompletedJobAsync(world, customer, worker, "10:00");

        var waiting = await Json(await _client.Get(customer.Account, Pending));
        var before = await Json(await _client.Get(customer.Account, Booking(first)));
        var listBefore = await Json(await _client.Get(customer.Account, BookingsUrl + "?group=past"));
        var written = await WriteReview(customer.Account, first, new { rating = 4, comment = "  On time and tidy.  " });
        var twice = await WriteReview(customer.Account, first, new { rating = 5 });
        var after = await Json(await _client.Get(customer.Account, Booking(first)));
        var listAfter = await Json(await _client.Get(customer.Account, BookingsUrl + "?group=past"));
        var mine = await Json(await _client.Get(customer.Account, MyReviews));
        var publicOne = await Json(await _client.GetAsync(PublicReviews(worker)));

        Assert.Equal(HttpStatusCode.Created, written.StatusCode);
        var body = await Json(written);
        Assert.Equal(4, body.GetProperty("rating").GetInt32());
        Assert.Equal("On time and tidy.", body.GetProperty("comment").GetString());
        Assert.Equal(first, waiting.GetProperty("items")[0].GetProperty("bookingId").GetString());
        Assert.Contains("review", Strings(before.GetProperty("allowedActions")));
        Assert.False(before.GetProperty("reviewed").GetBoolean());
        Assert.Equal(before.GetProperty("completedAtUtc").GetDateTime().AddDays(14),
            before.GetProperty("reviewDueAtUtc").GetDateTime());
        Assert.Equal("review-available", listBefore.GetProperty("items")[0].GetProperty("actionNeeded").GetString());
        Assert.Equal("DUPLICATE_REVIEW", await Code(twice));
        Assert.DoesNotContain("review", Strings(after.GetProperty("allowedActions")));
        Assert.True(after.GetProperty("reviewed").GetBoolean());
        Assert.Equal(JsonValueKind.Null, listAfter.GetProperty("items")[0].GetProperty("actionNeeded").ValueKind);
        Assert.Empty((await Json(await _client.Get(customer.Account, Pending))).GetProperty("items").EnumerateArray());
        var myReview = mine.GetProperty("items")[0];
        Assert.Equal(first, myReview.GetProperty("booking").GetProperty("publicId").GetString());
        Assert.False(myReview.GetProperty("isHidden").GetBoolean());
        Assert.Equal(JsonValueKind.Null, myReview.GetProperty("reply").ValueKind);

        // Fewer than 3 reviews: counted, but shown as a new provider without an average.
        Assert.Equal(1, publicOne.GetProperty("summary").GetProperty("ratingCount").GetInt32());
        Assert.Equal(JsonValueKind.Null, publicOne.GetProperty("summary").GetProperty("ratingAverage").ValueKind);
        var shown = publicOne.GetProperty("items")[0];
        Assert.Equal("Sita", shown.GetProperty("reviewerFirstName").GetString());
        Assert.Equal("On time and tidy.", shown.GetProperty("comment").GetString());

        await WriteReview(customer.Account, await CompletedJobAsync(world, customer, worker, "12:00"), new { rating = 5 });
        await WriteReview(customer.Account, await CompletedJobAsync(world, customer, worker, "14:00"), new { rating = 5 });
        var publicThree = await Json(await _client.GetAsync(PublicReviews(worker)));
        var stored = await ProviderAsync(worker.Provider.Id);

        Assert.Equal(3, stored.RatingCount);
        Assert.Equal(4.67m, stored.RatingAverage);
        Assert.Equal(4.67m, publicThree.GetProperty("summary").GetProperty("ratingAverage").GetDecimal());
        Assert.Equal([5, 5, 4], publicThree.GetProperty("items").EnumerateArray()
            .Select(r => r.GetProperty("rating").GetInt32()));
    }

    [DatabaseFact]
    public async Task Reviews_are_refused_before_completion_after_14_days_while_disputed_and_for_others()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var stranger = await world.CustomerAsync("Gita Rai");
        var worker = await world.WorkerAsync();
        var submitted = await SubmittedJobAsync(world, customer, worker, "10:00");
        var late = await CompletedJobAsync(world, customer, worker, "12:00");
        var disputed = await CompletedJobAsync(world, customer, worker, "14:00");
        await MoveCompletionBackAsync(late, days: 15);
        await _client.Post(customer.Account, Booking(disputed) + "/report-problem",
            new { categoryCode = "poor-quality", description = "The tap still drips after the visit." });

        var notDone = await WriteReview(customer.Account, submitted, new { rating = 5 });
        var tooLate = await WriteReview(customer.Account, late, new { rating = 5 });
        var whileDisputed = await WriteReview(customer.Account, disputed, new { rating = 5 });
        var notTheirs = await WriteReview(stranger.Account, late, new { rating = 5 });
        var sixStars = await WriteReview(customer.Account, late, new { rating = 6 });
        var noStars = await WriteReview(customer.Account, late, new { comment = "Fine." });
        var longComment = await WriteReview(customer.Account, late, new { rating = 3, comment = new string('a', 1001) });
        var byWorker = await WriteReview(worker.Account, late, new { rating = 5 });
        var waiting = await Json(await _client.Get(customer.Account, Pending));
        var lateDetail = await Json(await _client.Get(customer.Account, Booking(late)));

        Assert.Equal("REVIEW_NOT_ALLOWED", await Code(notDone));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, notDone.StatusCode);
        Assert.Equal("REVIEW_WINDOW_CLOSED", await Code(tooLate));
        Assert.Equal("REVIEW_NOT_ALLOWED", await Code(whileDisputed));
        Assert.Equal(HttpStatusCode.NotFound, notTheirs.StatusCode);
        Assert.Equal("OUT_OF_RANGE", await FieldCode(sixStars, "rating"));
        Assert.Equal("REQUIRED", await FieldCode(noStars, "rating"));
        Assert.Equal("MAX_LENGTH", await FieldCode(longComment, "comment"));
        Assert.Equal(HttpStatusCode.Forbidden, byWorker.StatusCode);
        Assert.Empty(waiting.GetProperty("items").EnumerateArray());
        Assert.DoesNotContain("review", Strings(lateDetail.GetProperty("allowedActions")));
        Assert.Equal(0, (await ProviderAsync(worker.Provider.Id)).RatingCount);
    }

    [DatabaseFact]
    public async Task A_company_review_keeps_the_member_privately_and_hidden_reviews_stay_off_the_profile()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var company = await world.CompanyAsync(freeMembers: 0);
        var bikash = await world.MemberAsync(company, "Bikash Rai");
        var bookingId = await _client.BookAsync(customer,
            world.Request(customer, company, await world.TomorrowAsync(), expectedTotal: 700));
        await _client.Post(company.Account, Booking(bookingId) + "/accept", new { });
        await _client.Post(company.Account, Booking(bookingId) + "/assign", new { memberUserId = bikash.PublicId });
        await WorkUntilCompletedAsync(customer, bikash, bookingId);

        var written = await WriteReview(customer.Account, bookingId, new { rating = 2, comment = "Late and messy." });
        var stored = await ReviewOfAsync(bookingId);
        await _factory.WithDbAsync(async db =>
        {
            var review = await db.Set<Review>().SingleAsync(r => r.Id == stored.Id);
            review.HiddenAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
        });
        var publicList = await Json(await _client.GetAsync(PublicReviews(company)));
        var mine = await Json(await _client.Get(customer.Account, MyReviews));

        Assert.Equal(HttpStatusCode.Created, written.StatusCode);
        Assert.Equal(bikash.UserId, stored.MemberUserId);
        Assert.Equal(company.Provider.Id, stored.ProviderId);
        Assert.Empty(publicList.GetProperty("items").EnumerateArray());
        Assert.True(mine.GetProperty("items")[0].GetProperty("isHidden").GetBoolean());
    }

    [DatabaseFact]
    public async Task A_review_can_never_be_changed()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await CompletedJobAsync(world, customer, worker, "10:00");
        await WriteReview(customer.Account, bookingId, new { rating = 1 });
        var reviewId = (await ReviewOfAsync(bookingId)).Id;

        // The refused change also ends the test's database transaction, so it is the only check.
        var error = await Assert.ThrowsAnyAsync<Exception>(() => _factory.WithDbAsync(db =>
            db.Database.ExecuteSqlAsync($"UPDATE trs.Reviews SET Rating = 5 WHERE Id = {reviewId}")));

        Assert.Contains("append-only", error.Message + error.InnerException?.Message, StringComparison.Ordinal);
    }

    [DatabaseFact]
    public async Task Unknown_or_unapproved_providers_have_no_public_reviews()
    {
        var response = await _client.GetAsync($"/api/v1/providers/{Guid.NewGuid()}/reviews");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---------- helpers ----------

    private static string PublicReviews(TestProvider provider) =>
        $"/api/v1/providers/{provider.Provider.PublicId}/reviews";

    private Task<HttpResponseMessage> WriteReview(TestAccount account, string bookingId, object body) =>
        _client.Post(account, Booking(bookingId) + "/review", body);

    private async Task<string> CodeAsync(TestCustomer customer, string bookingId, string purpose)
    {
        var view = await Json(await _client.Get(customer.Account, $"{Booking(bookingId)}/otp/{purpose}"));
        return view.GetProperty("code").GetString() ?? throw new InvalidOperationException("No code: " + view);
    }

    /// <summary>A fixed-price job tomorrow at the given time, taken to handed-in work.</summary>
    private async Task<string> SubmittedJobAsync(BookingTestWorld world, TestCustomer customer, TestProvider worker,
        string time)
    {
        var bookingId = await _client.BookAsync(customer,
            world.Request(customer, worker, await world.TomorrowAsync(time)));
        await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { });
        await WorkUntilSubmittedAsync(customer, worker.Account, bookingId);
        return bookingId;
    }

    private async Task<string> CompletedJobAsync(BookingTestWorld world, TestCustomer customer, TestProvider worker,
        string time)
    {
        var bookingId = await SubmittedJobAsync(world, customer, worker, time);
        await CompleteAsync(customer, worker.Account, bookingId);
        return bookingId;
    }

    private async Task WorkUntilSubmittedAsync(TestCustomer customer, TestAccount worker, string bookingId)
    {
        await _client.Post(worker, Booking(bookingId) + "/start-travel", new { });
        await _client.Post(worker, Booking(bookingId) + "/verify-arrival",
            new { code = await CodeAsync(customer, bookingId, "arrival") });
        await _client.Post(worker, Booking(bookingId) + "/start-work", new { });
        var submitted = await _client.Post(worker, Booking(bookingId) + "/submit-work",
            new { notes = "Fixed the leaking tap." });
        Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
    }

    private async Task WorkUntilCompletedAsync(TestCustomer customer, TestAccount worker, string bookingId)
    {
        await WorkUntilSubmittedAsync(customer, worker, bookingId);
        await CompleteAsync(customer, worker, bookingId);
    }

    private async Task CompleteAsync(TestCustomer customer, TestAccount worker, string bookingId)
    {
        var completed = await _client.Post(worker, Booking(bookingId) + "/verify-completion",
            new { code = await CodeAsync(customer, bookingId, "completion") });
        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
    }

    private Task MoveCompletionBackAsync(string bookingId, int days) =>
        _factory.WithDbAsync(async db =>
        {
            var booking = await db.Set<Booking>().SingleAsync(b => b.PublicId == Guid.Parse(bookingId));
            booking.CompletedAt = booking.CompletedAt!.Value.AddDays(-days);
            await db.SaveChangesAsync();
        });

    private Task<Provider> ProviderAsync(long providerId) =>
        _factory.WithDbValueAsync(db => db.Set<Provider>().AsNoTracking().SingleAsync(p => p.Id == providerId));

    private Task<Review> ReviewOfAsync(string bookingId) =>
        _factory.WithDbValueAsync(async db =>
        {
            var id = await db.Set<Booking>().Where(b => b.PublicId == Guid.Parse(bookingId)).Select(b => b.Id)
                .SingleAsync();
            return await db.Set<Review>().AsNoTracking().SingleAsync(r => r.BookingId == id);
        });
}
