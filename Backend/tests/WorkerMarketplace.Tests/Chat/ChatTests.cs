using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkerMarketplace.Application.Notifications;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Communication;
using WorkerMarketplace.Core.Identity;
using WorkerMarketplace.Tests.Bookings;
using WorkerMarketplace.Tests.Database;
using WorkerMarketplace.Tests.Files;
using WorkerMarketplace.Tests.Identity;
using WorkerMarketplace.Tests.Providers;
using static WorkerMarketplace.Tests.Bookings.BookingApi;

namespace WorkerMarketplace.Tests.Chat;

/// <summary>The booking chat (step 8.5, API §9, D-100). Real SQL Server, rolled back.</summary>
[Collection(DatabaseCollection.Name)]
public sealed class ChatTests : IDisposable
{
    private const string Threads = "/api/v1/messages/threads";
    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public ChatTests()
    {
        _factory = new AuthApiFactory(DatabaseFactAttribute.ConnectionString ?? "Data Source=(none)");
        _client = _factory.CreateHttpsClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private static string Messages(string bookingId) => Booking(bookingId) + "/messages";

    [DatabaseFact]
    public async Task Both_sides_chat_and_a_retried_send_is_one_message()
    {
        var (world, customer, worker, bookingId) = await AcceptedAsync();
        var clientMessageId = Guid.NewGuid();

        var first = await Send(customer.Account, bookingId, new { clientMessageId, body = "  Please bring a spare washer.  " });
        var again = await Send(customer.Account, bookingId, new { clientMessageId, body = "  Please bring a spare washer.  " });
        var reply = await Send(worker.Account, bookingId, new { clientMessageId = Guid.NewGuid(), body = "Sure, I'm 10 minutes away" });

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal(HttpStatusCode.Created, reply.StatusCode);
        var sent = await Json(first);
        Assert.Equal((await Json(again)).GetProperty("messageId").GetString(), sent.GetProperty("messageId").GetString());
        Assert.Equal("Please bring a spare washer.", sent.GetProperty("body").GetString());
        Assert.Equal("Customer", sent.GetProperty("senderRole").GetString());
        Assert.True(sent.GetProperty("fromMe").GetBoolean());

        var page = await Json(await _client.Get(worker.Account, Messages(bookingId)));
        var items = page.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(2, items.Count); // the retry made no second row
        Assert.Equal("Sure, I'm 10 minutes away", items[0].GetProperty("body").GetString()); // newest first
        Assert.True(items[0].GetProperty("fromMe").GetBoolean());
        Assert.False(items[1].GetProperty("fromMe").GetBoolean());
        Assert.Equal("Open", page.GetProperty("chatState").GetString());
        Assert.Equal("Sita", page.GetProperty("counterpart").GetProperty("displayName").GetString());
        // The worker hasn't marked the customer's message read yet, but the customer read their own.
        Assert.Equal(sent.GetProperty("messageId").GetString(), page.GetProperty("readByOthersUpTo").GetString());

        // Threads: the customer sees one unread message from "Hari T."; the worker sees none (their own reply is newest).
        var customerThreads = await Json(await _client.Get(customer.Account, Threads));
        var thread = Assert.Single(customerThreads.GetProperty("items").EnumerateArray());
        Assert.Equal(bookingId, thread.GetProperty("bookingId").GetString());
        Assert.Equal("Hari T.", thread.GetProperty("counterpart").GetProperty("displayName").GetString());
        Assert.Equal(1, thread.GetProperty("unreadCount").GetInt32());
        Assert.Equal("Sure, I'm 10 minutes away", thread.GetProperty("lastMessage").GetProperty("preview").GetString());
        Assert.False(thread.GetProperty("lastMessage").GetProperty("fromMe").GetBoolean());
        Assert.Equal("Customer", thread.GetProperty("side").GetString());
        var workerThread = Assert.Single((await Json(await _client.Get(worker.Account, Threads))).GetProperty("items").EnumerateArray());
        Assert.Equal("Sita", workerThread.GetProperty("counterpart").GetProperty("displayName").GetString());
        Assert.Equal(0, workerThread.GetProperty("unreadCount").GetInt32());

        // Marking read moves the pointer forward only.
        var newest = items[0].GetProperty("messageId").GetString()!;
        var oldest = items[1].GetProperty("messageId").GetString()!;
        Assert.Equal(HttpStatusCode.NoContent, (await MarkRead(customer.Account, bookingId, newest)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await MarkRead(customer.Account, bookingId, oldest)).StatusCode);
        var after = await Json(await _client.Get(customer.Account, Messages(bookingId)));
        Assert.Equal(newest, after.GetProperty("lastReadMessageId").GetString());
        var read = Assert.Single((await Json(await _client.Get(customer.Account, Threads))).GetProperty("items").EnumerateArray());
        Assert.Equal(0, read.GetProperty("unreadCount").GetInt32());

        // Catch-up after a live event: only the newer ones.
        var newer = await Json(await _client.Get(customer.Account, Messages(bookingId) + "?afterMessageId=" + oldest));
        Assert.Equal(newest, Assert.Single(newer.GetProperty("items").EnumerateArray()).GetProperty("messageId").GetString());
        _ = world;
    }

    [DatabaseFact]
    public async Task Outsiders_get_not_found_staff_get_forbidden_and_a_request_has_no_chat_yet()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var stranger = await world.CustomerAsync("Gita Rai");
        var worker = await world.WorkerAsync();
        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync()));
        var staff = await TestAccounts.CreateAsync(_factory, [RoleId.SupportAgent], staffPermissions: ["cases.assigned"],
            app: ClientApp.AdminWeb, activeRole: RoleId.SupportAgent);

        var notOpen = await Send(customer.Account, bookingId, new { clientMessageId = Guid.NewGuid(), body = "Hello" });
        var strangerRead = await _client.Get(stranger.Account, Messages(bookingId));
        var strangerSend = await Send(stranger.Account, bookingId, new { clientMessageId = Guid.NewGuid(), body = "Hi" });
        var staffRead = await _client.Get(staff, Messages(bookingId));
        var staffThreads = await _client.Get(staff, Threads);
        var page = await Json(await _client.Get(customer.Account, Messages(bookingId)));

        Assert.Equal(HttpStatusCode.Conflict, notOpen.StatusCode);
        Assert.Equal("CHAT_NOT_OPEN", await Code(notOpen));
        Assert.Equal(HttpStatusCode.NotFound, strangerRead.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, strangerSend.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, staffRead.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, staffThreads.StatusCode);
        Assert.Equal("NotOpen", page.GetProperty("chatState").GetString());
        Assert.Empty(page.GetProperty("items").EnumerateArray());
    }

    [DatabaseFact]
    public async Task Cancelling_makes_it_read_only_and_so_does_the_eighth_day_after_completion()
    {
        var (world, customer, worker, bookingId) = await AcceptedAsync();
        Assert.Equal(HttpStatusCode.Created,
            (await Send(customer.Account, bookingId, new { clientMessageId = Guid.NewGuid(), body = "See you tomorrow" })).StatusCode);
        var cancelled = await _client.Post(customer.Account, Booking(bookingId) + "/cancel",
            new { reasonCode = "changed-my-mind", expectedFee = 0 });
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);

        var afterCancel = await Send(worker.Account, bookingId, new { clientMessageId = Guid.NewGuid(), body = "Okay" });
        var stillReadable = await Json(await _client.Get(worker.Account, Messages(bookingId)));
        Assert.Equal(HttpStatusCode.Conflict, afterCancel.StatusCode);
        Assert.Equal("CHAT_READ_ONLY", await Code(afterCancel));
        Assert.Equal("ReadOnly", stillReadable.GetProperty("chatState").GetString());
        Assert.Single(stillReadable.GetProperty("items").EnumerateArray());

        // A completed booking: open for 7 days, then read-only.
        var second = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync("14:00")));
        await _client.Post(worker.Account, Booking(second) + "/accept", new { });
        await SetCompletedAsync(second, _factory.Clock.UtcNow.UtcDateTime.AddDays(-6));
        var day7 = await Send(customer.Account, second, new { clientMessageId = Guid.NewGuid(), body = "Thanks!" });
        await SetCompletedAsync(second, _factory.Clock.UtcNow.UtcDateTime.AddDays(-8));
        var day8 = await Send(customer.Account, second, new { clientMessageId = Guid.NewGuid(), body = "One more thing" });
        Assert.Equal(HttpStatusCode.Created, day7.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, day8.StatusCode);
        Assert.Equal("CHAT_READ_ONLY", await Code(day8));
    }

    [DatabaseFact]
    public async Task Messages_need_text_or_one_photo_and_sending_is_limited_per_minute()
    {
        var (world, customer, _, bookingId) = await AcceptedAsync();
        var journey = new ProviderJourney(_factory, _client, world.Data);
        var photo = await journey.UploadAsync(customer.Account, TestImages.JpegWithGps(), "ChatPhoto");
        var caseUpload = await journey.UploadAsync(customer.Account, TestImages.JpegWithGps(), "CaseEvidence");

        var empty = await Send(customer.Account, bookingId, new { clientMessageId = Guid.NewGuid(), body = "   " });
        var tooLong = await Send(customer.Account, bookingId, new { clientMessageId = Guid.NewGuid(), body = new string('a', 2001) });
        var wrongPurpose = await Send(customer.Account, bookingId, new { clientMessageId = Guid.NewGuid(), uploadId = caseUpload });
        var withPhoto = await Send(customer.Account, bookingId, new { clientMessageId = Guid.NewGuid(), uploadId = photo });
        var samePhoto = await Send(customer.Account, bookingId, new { clientMessageId = Guid.NewGuid(), uploadId = photo });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, empty.StatusCode);
        Assert.Equal("REQUIRED", await FieldCode(empty, "body"));
        Assert.Equal("MAX_LENGTH", await FieldCode(tooLong, "body"));
        Assert.Equal("UPLOAD_INVALID", await FieldCode(wrongPurpose, "uploadId"));
        Assert.Equal(HttpStatusCode.Created, withPhoto.StatusCode);
        var photoMessage = await Json(withPhoto);
        Assert.Equal(JsonValueKind.Null, photoMessage.GetProperty("body").ValueKind);
        Assert.Equal(photo.ToString(), photoMessage.GetProperty("photo").GetProperty("fileId").GetString());
        Assert.StartsWith("http", photoMessage.GetProperty("photo").GetProperty("url").GetString());
        Assert.Equal("UPLOAD_INVALID", await FieldCode(samePhoto, "uploadId"));

        // 60 a minute: one is already sent above, so 59 more fit and the next is refused.
        for (var i = 0; i < 59; i++)
        {
            var ok = await Send(customer.Account, bookingId, new { clientMessageId = Guid.NewGuid(), body = $"msg {i}" });
            Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
        }

        var tooFast = await Send(customer.Account, bookingId, new { clientMessageId = Guid.NewGuid(), body = "one too many" });
        Assert.Equal(HttpStatusCode.TooManyRequests, tooFast.StatusCode);
        Assert.Equal("RATE_LIMITED", await Code(tooFast));
        _factory.Clock.Advance(TimeSpan.FromSeconds(61));
        Assert.Equal(HttpStatusCode.Created,
            (await Send(customer.Account, bookingId, new { clientMessageId = Guid.NewGuid(), body = "later" })).StatusCode);
    }

    [DatabaseFact]
    public async Task A_message_can_be_reported_once_and_stays_as_it_was()
    {
        var (_, customer, worker, bookingId) = await AcceptedAsync();
        var sent = await Json(await Send(worker.Account, bookingId,
            new { clientMessageId = Guid.NewGuid(), body = "Pay me in cash outside the app" }));
        var messageId = sent.GetProperty("messageId").GetString()!;
        var report = $"/api/v1/messages/{messageId}/report";

        var reasons = await Json(await _client.Get(customer.Account, "/api/v1/messages/report-reasons"));
        var own = await _client.Post(worker.Account, report, new { reasonCode = "spam-or-scam" });
        var unknown = await _client.Post(customer.Account, report, new { reasonCode = "not-a-reason" });
        var otherWithoutNote = await _client.Post(customer.Account, report, new { reasonCode = "other" });
        var ok = await _client.Post(customer.Account, report, new { reasonCode = "off-platform-payment" });
        var twice = await _client.Post(customer.Account, report, new { reasonCode = "spam-or-scam" });

        Assert.Contains("off-platform-payment", reasons.EnumerateArray().Select(r => r.GetProperty("code").GetString()));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, own.StatusCode);
        Assert.Equal("INVALID_VALUE", await FieldCode(unknown, "reasonCode"));
        Assert.Equal("REQUIRED", await FieldCode(otherWithoutNote, "note"));
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, twice.StatusCode);
        Assert.Equal("ALREADY_REPORTED", await Code(twice));

        var item = Assert.Single((await Json(await _client.Get(customer.Account, Messages(bookingId))))
            .GetProperty("items").EnumerateArray());
        Assert.True(item.GetProperty("reportedByMe").GetBoolean());
        Assert.Equal("Pay me in cash outside the app", item.GetProperty("body").GetString());

        // The database refuses to change or delete a message (append-only).
        var change = await Record.ExceptionAsync(() => _factory.WithDbAsync(db =>
            db.Database.ExecuteSqlRawAsync("UPDATE com.Messages SET Body = N'changed' WHERE PublicId = {0}", Guid.Parse(messageId))));
        Assert.NotNull(change);
        Assert.Contains("append-only", change.ToString());
    }

    [DatabaseFact]
    public async Task Each_message_is_pushed_but_the_list_keeps_one_grouped_entry_until_read()
    {
        var (_, customer, worker, bookingId) = await AcceptedAsync();
        await ProcessAsync(); // the booking events
        var token = await AddTokenAsync(customer.Account, ClientApp.CustomerApp);
        _factory.Push.Sent.Clear();

        for (var i = 1; i <= 3; i++)
        {
            await Send(worker.Account, bookingId, new { clientMessageId = Guid.NewGuid(), body = $"Message {i} with 9800000000" });
            await ProcessAsync();
        }

        Assert.Equal(3, _factory.Push.Sent.Count(p => p.Token == token));
        Assert.All(_factory.Push.Sent, p => Assert.DoesNotContain("9800000000", p.Title));
        Assert.Equal($"workermarketplace://booking/{bookingId}/chat", _factory.Push.Sent.Last().Data["url"]);
        var entries = await ChatEntriesAsync(customer.Account.UserId);
        var entry = Assert.Single(entries);
        Assert.Equal("3 new messages", entry.Title);
        Assert.StartsWith("From Hari about the ", entry.Body);
        Assert.DoesNotContain("9800000000", entry.Body); // never the message text
        Assert.Equal($"/bookings/{bookingId}/chat", entry.DeepLink);
        Assert.Null(entry.ReadAt);
        Assert.Empty(await ChatEntriesAsync(worker.Account.UserId)); // never told about their own messages

        // Reading the chat marks the entry read; the next message starts a new one.
        var newest = (await Json(await _client.Get(customer.Account, Messages(bookingId))))
            .GetProperty("items")[0].GetProperty("messageId").GetString()!;
        await MarkRead(customer.Account, bookingId, newest);
        Assert.NotNull(Assert.Single(await ChatEntriesAsync(customer.Account.UserId)).ReadAt);
        await Send(worker.Account, bookingId, new { clientMessageId = Guid.NewGuid(), body = "Message 4" });
        await ProcessAsync();
        var now = await ChatEntriesAsync(customer.Account.UserId);
        Assert.Equal(2, now.Count);
        Assert.Equal("New message", now[^1].Title);
        Assert.Null(now[^1].ReadAt);
    }

    // ---------- helpers ----------

    private async Task<(BookingTestWorld World, TestCustomer Customer, TestProvider Worker, string BookingId)> AcceptedAsync()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync()));
        var accepted = await _client.Post(worker.Account, Booking(bookingId) + "/accept", new { });
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        return (world, customer, worker, bookingId);
    }

    private Task<HttpResponseMessage> Send(TestAccount account, string bookingId, object body) =>
        _client.SendAsync(account, HttpMethod.Post, Messages(bookingId), body);

    private Task<HttpResponseMessage> MarkRead(TestAccount account, string bookingId, string messageId) =>
        _client.SendAsync(account, HttpMethod.Post, Messages(bookingId) + "/read", new { lastReadMessageId = messageId });

    private Task SetCompletedAsync(string bookingId, DateTime completedAt) =>
        _factory.WithDbAsync(db => db.Set<Booking>().Where(b => b.PublicId == Guid.Parse(bookingId))
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.Status, BookingStatus.Completed)
                .SetProperty(b => b.CompletedAt, completedAt)));

    private async Task<int> ProcessAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<OutboxProcessor>().ProcessDueAsync(default);
    }

    private async Task<string> AddTokenAsync(TestAccount account, ClientApp app)
    {
        var token = $"ExponentPushToken[test-{Guid.NewGuid():N}]";
        await _factory.WithDbAsync(async db =>
        {
            db.Add(new DeviceToken
            {
                UserId = account.UserId, App = app, Platform = "android", Token = token, LastSeenAt = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
        });
        return token;
    }

    private Task<List<Notification>> ChatEntriesAsync(long userId) =>
        _factory.WithDbValueAsync(db => db.Set<Notification>().AsNoTracking()
            .Where(n => n.UserId == userId && n.Type == "message.new").OrderBy(n => n.Id).ToListAsync());
}
