using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Core.Trust;
using WorkerMarketplace.Tests.Bookings;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Files;
using WorkerMarketplace.Tests.Identity;
using WorkerMarketplace.Tests.Providers;
using static WorkerMarketplace.Tests.Bookings.BookingApi;

namespace WorkerMarketplace.Tests.Trust;

/// <summary>
/// Cases seen by the people involved: complaints, no-show reports, disputes and support contacts; the list, the
/// detail with messages and photos, and replies. Real SQL Server, rolled back.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class CaseTests : IDisposable
{
    private const string Cases = "/api/v1/cases";
    private const string Description = "Asked for Rs. 300 extra in cash for parts.";

    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public CaseTests()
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
    public async Task A_complaint_is_seen_by_both_sides_and_both_can_add_messages()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var stranger = await world.CustomerAsync("Gita Rai");
        var worker = await world.WorkerAsync();
        var bookingId = await AcceptedJobAsync(world, customer, worker);
        var journey = new ProviderJourney(_factory, _client, world.Data);
        var photo = await journey.UploadAsync(customer.Account, TestImages.JpegWithGps(), "CaseEvidence");

        var raised = await Raise(customer.Account, new
        {
            type = "Complaint", bookingId, categoryCode = "charged-more-than-agreed", description = $"  {Description}  ",
            uploadIds = new[] { photo },
        });
        Assert.Equal(HttpStatusCode.Created, raised.StatusCode);
        var created = await Json(raised);
        var caseId = created.GetProperty("publicId").GetString()!;
        Assert.StartsWith("CS-", created.GetProperty("caseNumber").GetString());
        Assert.Equal("Open", created.GetProperty("status").GetString());
        Assert.Equal(bookingId, created.GetProperty("booking").GetProperty("publicId").GetString());
        Assert.Equal("Accepted", created.GetProperty("booking").GetProperty("status").GetString());

        var reply = await _client.Post(worker.Account, $"{Cases}/{caseId}/messages",
            new { body = "I only asked for the agreed price." });
        await AddInternalNoteAsync(caseId, "Support only: check the call log.");
        var customerList = await Json(await _client.Get(customer.Account, Cases + "?status=open"));
        var workerList = await Json(await _client.Get(worker.Account, Cases + "?side=about-me"));
        var closedList = await Json(await _client.Get(customer.Account, Cases + "?status=closed"));
        var strangerList = await Json(await _client.Get(stranger.Account, Cases));
        var strangerDetail = await _client.Get(stranger.Account, $"{Cases}/{caseId}");
        var detail = await Json(await _client.Get(customer.Account, $"{Cases}/{caseId}"));

        Assert.Equal(HttpStatusCode.Created, reply.StatusCode);
        var mine = customerList.GetProperty("items")[0];
        Assert.Equal(caseId, mine.GetProperty("publicId").GetString());
        Assert.Equal("Raised", mine.GetProperty("side").GetString());
        Assert.Equal("Complaint", mine.GetProperty("type").GetString());
        Assert.Equal("Charged more than agreed", mine.GetProperty("category").GetProperty("label").GetString());
        Assert.Equal("AboutMe", workerList.GetProperty("items")[0].GetProperty("side").GetString());
        Assert.Empty(closedList.GetProperty("items").EnumerateArray());
        Assert.Empty(strangerList.GetProperty("items").EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, strangerDetail.StatusCode);

        var messages = detail.GetProperty("messages").EnumerateArray().ToList();
        Assert.Equal(["You", "You", "OtherParty"], messages.Select(m => m.GetProperty("authorRole").GetString()));
        Assert.Equal(Description, messages[0].GetProperty("body").GetString());
        Assert.Equal(photo.ToString(), messages[1].GetProperty("photo").GetProperty("fileId").GetString());
        Assert.Contains("/files/content/", messages[1].GetProperty("photo").GetProperty("url").GetString());
        Assert.DoesNotContain(messages, m => m.GetProperty("body").GetString()?.Contains("Support only") == true);
        Assert.Equal(1, detail.GetProperty("photoCount").GetInt32());
        Assert.Equal("Open", detail.GetProperty("timeline")[0].GetProperty("status").GetString());

        // Photos: 5 at a time; a message needs text or a photo; nothing can be added once the case is closed.
        var tooMany = await _client.Post(customer.Account, $"{Cases}/{caseId}/messages",
            new { body = "More photos", uploadIds = Enumerable.Range(0, 6).Select(_ => Guid.NewGuid()).ToArray() });
        var empty = await _client.Post(customer.Account, $"{Cases}/{caseId}/messages", new { body = "  " });
        await SetStatusAsync(caseId, CaseStatus.Resolved);
        var afterClosing = await _client.Post(customer.Account, $"{Cases}/{caseId}/messages", new { body = "Thanks." });
        var closedNow = await Json(await _client.Get(customer.Account, Cases + "?status=closed"));

        Assert.Equal("PHOTO_LIMIT_REACHED", await FieldCode(tooMany, "uploadIds"));
        Assert.Equal("REQUIRED", await FieldCode(empty, "body"));
        Assert.Equal(HttpStatusCode.Conflict, afterClosing.StatusCode);
        Assert.Equal("CASE_CLOSED", await Code(afterClosing));
        Assert.Equal(caseId, closedNow.GetProperty("items")[0].GetProperty("publicId").GetString());
    }

    [DatabaseFact]
    public async Task A_no_show_can_be_reported_only_after_the_grace_time_and_before_arrival()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await AcceptedJobAsync(world, customer, worker);
        var noShow = new { type = "NoShow", bookingId, description = "Nobody came and the phone is off." };

        var tooEarly = await Raise(customer.Account, noShow);
        await MoveSlotStartAsync(bookingId, DateTime.UtcNow.AddMinutes(-20));
        var stillEarly = await Raise(customer.Account, noShow);
        await MoveSlotStartAsync(bookingId, DateTime.UtcNow.AddMinutes(-31));
        var reported = await Raise(customer.Account, noShow);
        var booking = await Json(await _client.Get(customer.Account, Booking(bookingId)));
        await _client.Post(customer.Account, Booking(bookingId) + "/cancel", new { reasonCode = "changed-my-mind", expectedFee = 0 });
        var cancelledBooking = await Raise(customer.Account, noShow);
        var cancelledStatus = (await Json(await _client.Get(customer.Account, Booking(bookingId)))).GetProperty("status").GetString();

        Assert.Equal("NO_SHOW_TOO_EARLY", await Code(tooEarly));
        Assert.Equal("NO_SHOW_TOO_EARLY", await Code(stillEarly));
        Assert.Equal(HttpStatusCode.Created, reported.StatusCode);
        var created = await Json(reported);
        Assert.Equal("NoShow", created.GetProperty("type").GetString());
        Assert.Equal("Accepted", booking.GetProperty("status").GetString());
        var detail = await Json(await _client.Get(customer.Account, $"{Cases}/{created.GetProperty("publicId").GetString()}"));
        Assert.Equal("no-show", detail.GetProperty("category").GetProperty("code").GetString());
        Assert.Equal("Cancelled", cancelledStatus);
        Assert.Equal(HttpStatusCode.Conflict, cancelledBooking.StatusCode);
    }

    [DatabaseFact]
    public async Task Support_contacts_have_no_booking_and_stay_open_to_suspended_customers()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await AcceptedJobAsync(world, customer, worker);
        var contact = new { type = "ContactSupport", categoryCode = "account-or-login", description = "I can't change my phone number." };

        var withBooking = await Raise(customer.Account, new
        {
            type = "ContactSupport", bookingId, categoryCode = "other", description = "A question about this job.",
        });
        var wrongList = await Raise(customer.Account, new
        {
            type = "ContactSupport", categoryCode = "poor-quality", description = "This is the wrong topic list.",
        });
        var shortText = await Raise(customer.Account, new
        {
            type = "Complaint", bookingId, categoryCode = "other", description = "Bad.",
        });
        var systemType = await Raise(customer.Account, new
        {
            type = "CompletionFollowUp", bookingId, categoryCode = "other", description = "Opened by the system only.",
        });
        var byWorker = await Raise(worker.Account, contact);
        await SetUserStatusAsync(customer.Account.UserId, UserStatus.Suspended);
        var whileSuspended = await Raise(customer.Account, contact);
        var complaintWhileSuspended = await Raise(customer.Account, new
        {
            type = "Complaint", bookingId, categoryCode = "other", description = "The worker was very late today.",
        });
        var categories = await Json(await _client.Get(customer.Account, Cases + "/categories"));

        Assert.Equal("INVALID_VALUE", await FieldCode(withBooking, "bookingId"));
        Assert.Equal("INVALID_VALUE", await FieldCode(wrongList, "categoryCode"));
        Assert.Equal("MIN_LENGTH", await FieldCode(shortText, "description"));
        Assert.Equal("INVALID_VALUE", await FieldCode(systemType, "type"));
        Assert.Equal(HttpStatusCode.Forbidden, byWorker.StatusCode);
        Assert.Equal(HttpStatusCode.Created, whileSuspended.StatusCode);
        var created = await Json(whileSuspended);
        Assert.Equal(JsonValueKind.Null, created.GetProperty("booking").ValueKind);
        Assert.Equal("ACCOUNT_SUSPENDED", await Code(complaintWhileSuspended));
        Assert.Contains("no-show", Codes(categories.GetProperty("booking")));
        Assert.Contains("account-or-login", Codes(categories.GetProperty("contactSupport")));
        Assert.DoesNotContain("account-or-login", Codes(categories.GetProperty("booking")));
    }

    [DatabaseFact]
    public async Task A_dispute_raised_as_a_case_disputes_the_handed_in_work()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await AcceptedJobAsync(world, customer, worker);
        await _client.Post(worker.Account, Booking(bookingId) + "/start-travel", new { });
        await _client.Post(worker.Account, Booking(bookingId) + "/verify-arrival",
            new { code = await OtpAsync(customer, bookingId, "arrival") });
        await _client.Post(worker.Account, Booking(bookingId) + "/start-work", new { });
        await _client.Post(worker.Account, Booking(bookingId) + "/submit-work", new { notes = "Fixed the tap." });

        var raised = await Raise(customer.Account, new
        {
            type = "Dispute", bookingId, categoryCode = "work-not-completed", description = "The tap still drips after the visit.",
        });
        var list = await Json(await _client.Get(customer.Account, Cases));

        Assert.Equal(HttpStatusCode.Created, raised.StatusCode);
        var created = await Json(raised);
        Assert.Equal("Dispute", created.GetProperty("type").GetString());
        Assert.Equal("Disputed", created.GetProperty("booking").GetProperty("status").GetString());
        Assert.Equal("Dispute", list.GetProperty("items")[0].GetProperty("type").GetString());
    }

    // ---------- helpers ----------

    private Task<HttpResponseMessage> Raise(TestAccount account, object body) => _client.Post(account, Cases, body);

    private static List<string?> Codes(JsonElement categories) =>
        categories.EnumerateArray().Select(c => c.GetProperty("code").GetString()).ToList();

    private async Task<string> AcceptedJobAsync(BookingTestWorld world, TestCustomer customer, TestProvider worker)
    {
        var bookingId = await _client.BookAsync(customer,
            world.Request(customer, worker, await world.TomorrowAsync("10:00")));
        var accepted = await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { });
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        return bookingId;
    }

    private async Task<string> OtpAsync(TestCustomer customer, string bookingId, string purpose)
    {
        var view = await Json(await _client.Get(customer.Account, $"{Booking(bookingId)}/otp/{purpose}"));
        return view.GetProperty("code").GetString() ?? throw new InvalidOperationException("No code: " + view);
    }

    private Task MoveSlotStartAsync(string bookingId, DateTime startUtc) =>
        _factory.WithDbAsync(async db =>
        {
            var booking = await db.Set<Booking>().SingleAsync(b => b.PublicId == Guid.Parse(bookingId));
            var length = booking.SlotEnd - booking.SlotStart;
            booking.SlotStart = startUtc;
            booking.SlotEnd = startUtc + length;
            await db.SaveChangesAsync();
        });

    private Task SetStatusAsync(string caseId, CaseStatus status) =>
        _factory.WithDbAsync(async db =>
        {
            var supportCase = await db.Set<SupportCase>().SingleAsync(c => c.PublicId == Guid.Parse(caseId));
            supportCase.Status = status;
            supportCase.ResolvedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
        });

    private Task SetUserStatusAsync(long userId, UserStatus status) =>
        _factory.WithDbAsync(async db =>
        {
            var user = await db.Set<User>().SingleAsync(u => u.Id == userId);
            user.Status = status;
            await db.SaveChangesAsync();
        });

    private Task AddInternalNoteAsync(string caseId, string body) =>
        _factory.WithDbAsync(async db =>
        {
            var id = await db.Set<SupportCase>().Where(c => c.PublicId == Guid.Parse(caseId)).Select(c => c.Id)
                .SingleAsync();
            db.Set<CaseMessage>().Add(new CaseMessage
            {
                CaseId = id, Visibility = CaseMessageVisibility.Internal, Body = body,
            });
            await db.SaveChangesAsync();
        });
}
