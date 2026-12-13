using System.Net;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Application.Trust;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Providers;
using WorkerMarketplace.Core.Trust;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Files;
using WorkerMarketplace.Tests.Identity;
using WorkerMarketplace.Tests.Providers;
using static WorkerMarketplace.Tests.Bookings.BookingApi;

namespace WorkerMarketplace.Tests.Bookings;

/// <summary>
/// Reporting a problem: the customer instead of confirming handed-in work, either side for 7 days after completion.
/// The booking becomes Disputed and a dispute case holds the description and photos. Real SQL Server, rolled back.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class BookingProblemTests : IDisposable
{
    private const string Description = "The tap still drips after the visit.";

    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public BookingProblemTests()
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
    public async Task Handed_in_work_reported_by_the_customer_becomes_disputed_and_is_not_completed()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await SubmittedJobAsync(world, customer, worker);
        var completionCode = await CodeAsync(customer, bookingId, "completion");
        var photo = await new ProviderJourney(_factory, _client, world.Data)
            .UploadAsync(customer.Account, TestImages.JpegWithGps(), "CaseEvidence");

        var before = await Json(await _client.Get(customer.Account, Booking(bookingId)));
        var reported = await Json(await Report(customer.Account, bookingId,
            new { categoryCode = "work-not-completed", description = Description, uploadIds = new[] { photo } }));
        var codeAfter = await _client.Post(worker.Account, Booking(bookingId) + "/verify-completion",
            new { code = completionCode });
        var twice = await Report(customer.Account, bookingId, Problem());
        var detail = await Json(await _client.Get(customer.Account, Booking(bookingId)));

        Assert.Contains("report-problem", Strings(before.GetProperty("allowedActions")));
        Assert.Equal("Disputed", reported.GetProperty("status").GetString());
        Assert.StartsWith("CS-", reported.GetProperty("case").GetProperty("caseNumber").GetString());
        Assert.Empty(reported.GetProperty("allowedActions").EnumerateArray());
        Assert.Equal(HttpStatusCode.Conflict, codeAfter.StatusCode);
        Assert.Equal("INVALID_STATE_TRANSITION", await Code(twice));
        Assert.Equal(System.Text.Json.JsonValueKind.Null,
            detail.GetProperty("contact").GetProperty("providerPhone").ValueKind);
        var stored = await StoredAsync(bookingId);
        Assert.True(stored.HasOpenDispute);
        Assert.Null(stored.CompletedAt);
        var facts = await CaseFactsAsync(stored.Id);
        Assert.Equal(CaseType.Dispute, facts.Case.Type);
        Assert.Equal(CaseStatus.Open, facts.Case.Status);
        Assert.Equal("Customer", facts.Case.RaisedByRole);
        Assert.Equal(await OwnerOfAsync(stored.ProviderId), facts.Case.AgainstUserId);
        Assert.True(facts.Case.FirstResponseDueAt > facts.Case.CreatedAt);
        Assert.True(facts.Case.ResolutionDueAt > facts.Case.FirstResponseDueAt);
        Assert.Equal([Description, null], facts.Messages.Select(m => m.Body));
        Assert.NotNull(facts.Messages[1].FileId);
        Assert.All(facts.Messages, m => Assert.Equal(CaseMessageVisibility.Parties, m.Visibility));
        Assert.Equal("report-problem", facts.LastAction);
    }

    [DatabaseFact]
    public async Task The_provider_can_report_only_after_completion_and_within_seven_days()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await SubmittedJobAsync(world, customer, worker);

        var beforeCompletion = await Report(worker.Account, bookingId, Problem());
        await _client.Post(worker.Account, Booking(bookingId) + "/verify-completion",
            new { code = await CodeAsync(customer, bookingId, "completion") });
        await MoveCompletionBackAsync(bookingId, days: 8);
        var tooLate = await Report(worker.Account, bookingId, Problem());
        await MoveCompletionBackAsync(bookingId, days: -2);
        var job = await Json(await _client.Get(worker.Account, ProviderJobs + "/" + bookingId));
        var inTime = await Json(await Report(worker.Account, bookingId,
            new { categoryCode = "payment-issue", description = "The customer has not paid for the work." }));

        Assert.Equal(HttpStatusCode.Forbidden, beforeCompletion.StatusCode);
        Assert.Equal("DISPUTE_WINDOW_CLOSED", await Code(tooLate));
        Assert.Contains("report-problem", Strings(job.GetProperty("allowedActions")));
        Assert.Equal("Disputed", inTime.GetProperty("status").GetString());
        var stored = await StoredAsync(bookingId);
        Assert.NotNull(stored.CompletedAt);
        var facts = await CaseFactsAsync(stored.Id);
        Assert.Equal("Provider", facts.Case.RaisedByRole);
        Assert.Equal(stored.CustomerUserId, facts.Case.AgainstUserId);
    }

    [DatabaseFact]
    public async Task Problems_are_refused_before_hand_in_and_for_others_and_bad_input_is_caught()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var stranger = await world.CustomerAsync("Gita Rai");
        var company = await world.CompanyAsync(freeMembers: 0);
        var bikash = await world.MemberAsync(company, "Bikash Rai");
        var worker = await world.WorkerAsync();
        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync()));
        await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { });
        var tooManyPhotos = Enumerable.Range(0, 6).Select(_ => Guid.NewGuid()).ToArray();

        var tooEarly = await Report(customer.Account, bookingId, Problem());
        var notTheirs = await Report(stranger.Account, bookingId, Problem());
        var byMember = await Report(bikash, bookingId, Problem());
        var shortText = await Report(customer.Account, bookingId,
            new { categoryCode = "poor-quality", description = "Bad." });
        var unknown = await Report(customer.Account, bookingId,
            new { categoryCode = "changed-my-mind", description = Description });
        var photos = await Report(customer.Account, bookingId,
            new { categoryCode = "poor-quality", description = Description, uploadIds = tooManyPhotos });

        Assert.Equal("INVALID_STATE_TRANSITION", await Code(tooEarly));
        Assert.Equal(HttpStatusCode.NotFound, notTheirs.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, byMember.StatusCode);
        Assert.Equal("MIN_LENGTH", await FieldCode(shortText, "description"));
        Assert.Equal("INVALID_VALUE", await FieldCode(unknown, "categoryCode"));
        Assert.Equal("PHOTO_LIMIT_REACHED", await FieldCode(photos, "uploadIds"));
        Assert.False((await StoredAsync(bookingId)).HasOpenDispute);
    }

    [DatabaseFact]
    public async Task Case_evidence_can_never_be_changed()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await SubmittedJobAsync(world, customer, worker);
        await Report(customer.Account, bookingId, Problem());
        var stored = await StoredAsync(bookingId);
        var caseId = (await CaseFactsAsync(stored.Id)).Case.Id;

        // The refused change also ends the test's database transaction, so it is the only check.
        var error = await Assert.ThrowsAnyAsync<Exception>(() => _factory.WithDbAsync(db =>
            db.Database.ExecuteSqlAsync(
                $"UPDATE trs.CaseMessages SET Body = N'Changed' WHERE CaseId = {caseId}")));

        Assert.Contains("append-only", error.Message + error.InnerException?.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("2026-12-13T10:00", "2026-12-13T14:00", "2026-12-16T10:00")] // during support hours
    [InlineData("2026-12-13T17:00", "2026-12-14T12:00", "2026-12-16T17:00")] // close to closing time
    [InlineData("2026-12-13T20:30", "2026-12-14T13:00", "2026-12-16T18:00")] // after closing
    [InlineData("2026-12-14T07:00", "2026-12-14T13:00", "2026-12-16T18:00")] // before opening
    public void Due_dates_count_only_support_hours_in_Kathmandu(string raisedLocal, string firstLocal,
        string resolutionLocal)
    {
        var raisedUtc = KathmanduToUtc(raisedLocal);

        var (firstResponseDue, resolutionDue) = SupportHours.DisputeDueDates(raisedUtc);

        Assert.Equal(KathmanduToUtc(firstLocal), firstResponseDue);
        Assert.Equal(KathmanduToUtc(resolutionLocal), resolutionDue);
    }

    // ---------- helpers ----------

    private static object Problem() => new { categoryCode = "poor-quality", description = Description };

    private static DateTime KathmanduToUtc(string local) =>
        DateTime.SpecifyKind(DateTime.Parse(local, System.Globalization.CultureInfo.InvariantCulture),
            DateTimeKind.Utc).AddMinutes(-345);

    private Task<HttpResponseMessage> Report(TestAccount account, string bookingId, object body) =>
        _client.Post(account, Booking(bookingId) + "/report-problem", body);

    private async Task<string> CodeAsync(TestCustomer customer, string bookingId, string purpose)
    {
        var view = await Json(await _client.Get(customer.Account, $"{Booking(bookingId)}/otp/{purpose}"));
        return view.GetProperty("code").GetString() ?? throw new InvalidOperationException("No code: " + view);
    }

    /// <summary>A fixed-price job taken all the way to handed-in work.</summary>
    private async Task<string> SubmittedJobAsync(BookingTestWorld world, TestCustomer customer, TestProvider worker)
    {
        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync()));
        await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { });
        await _client.Post(worker.Account, Booking(bookingId) + "/start-travel", new { });
        await _client.Post(worker.Account, Booking(bookingId) + "/verify-arrival",
            new { code = await CodeAsync(customer, bookingId, "arrival") });
        await _client.Post(worker.Account, Booking(bookingId) + "/start-work", new { });
        var submitted = await _client.Post(worker.Account, Booking(bookingId) + "/submit-work",
            new { notes = "Fixed the leaking tap." });
        Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        return bookingId;
    }

    /// <summary>Pretends the job was completed some days earlier (negative days move it forward again).</summary>
    private Task MoveCompletionBackAsync(string bookingId, int days) =>
        _factory.WithDbAsync(async db =>
        {
            var booking = await db.Set<Booking>().SingleAsync(b => b.PublicId == Guid.Parse(bookingId));
            booking.CompletedAt = booking.CompletedAt!.Value.AddDays(-days);
            await db.SaveChangesAsync();
        });

    private Task<Booking> StoredAsync(string bookingId) =>
        _factory.WithDbValueAsync(db => db.Set<Booking>().AsNoTracking()
            .SingleAsync(b => b.PublicId == Guid.Parse(bookingId)));

    private Task<long> OwnerOfAsync(long providerId) =>
        _factory.WithDbValueAsync(db => db.Set<Provider>().Where(p => p.Id == providerId)
            .Select(p => p.OwnerUserId).SingleAsync());

    private Task<CaseFacts> CaseFactsAsync(long bookingId) =>
        _factory.WithDbValueAsync(async db =>
        {
            var dispute = await db.Set<SupportCase>().AsNoTracking().SingleAsync(c => c.BookingId == bookingId);
            var messages = await db.Set<CaseMessage>().AsNoTracking().Where(m => m.CaseId == dispute.Id)
                .OrderBy(m => m.Id).ToListAsync();
            var lastAction = await db.Set<BookingStatusChange>().AsNoTracking()
                .Where(h => h.BookingId == bookingId).OrderByDescending(h => h.Id).Select(h => h.Action)
                .FirstAsync();
            return new CaseFacts(dispute, messages, lastAction);
        });

    private sealed record CaseFacts(SupportCase Case, List<CaseMessage> Messages, string LastAction);
}
