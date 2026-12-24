using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkerMarketplace.Core.Bookings;
using WorkerMarketplace.Core.Payments;
using WorkerMarketplace.Infrastructure.Payments;
using WorkerMarketplace.Tests.Bookings;
using WorkerMarketplace.Tests.Identity;
using static WorkerMarketplace.Tests.Bookings.BookingApi;

namespace WorkerMarketplace.Tests.Races;

/// <summary>
/// Requests that arrive at the very same moment (D-124 step 11.2, KI-023, NFR-REL-001/002): each one on its own
/// connection, changes kept, so the database's own locks and unique rules are what is tested. Whatever happens, no
/// request may fail with a server error, and the result must be as if they came one after another.
/// </summary>
public sealed class RaceTests : IDisposable
{
    private const int AtOnce = 5;
    private const string ReturnUrl = "http://localhost:5173/bookings/pay-return";
    private const string Webhook = "/api/v1/payments/webhook/test-gateway";

    private readonly AuthApiFactory _factory;
    private readonly HttpClient _client;

    public RaceTests()
    {
        _factory = new AuthApiFactory(RaceFactAttribute.ConnectionString ?? "Data Source=(none)", committed: true);
        _client = _factory.CreateHttpsClient();
    }

    private TestPaymentGateway Gateway => _factory.Services.GetRequiredService<TestPaymentGateway>();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [RaceFact]
    public async Task Five_accepts_of_one_request_at_once_accept_it_once()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var bookingId = await _client.BookAsync(customer, world.Request(customer, worker, await world.TomorrowAsync()));

        var answers = await AtTheSameMomentAsync(_ => _client.Post(worker.Account, Booking(bookingId) + "/accept", new { }));

        await AssertNoServerErrorAsync(answers);
        Assert.Single(answers, a => a.StatusCode == HttpStatusCode.OK);
        var booking = await StoredAsync(bookingId);
        Assert.Equal(BookingStatus.Accepted, booking.Status);
        Assert.Equal(1, await _factory.WithDbValueAsync(db => db.Set<BookingAssignment>().CountAsync(a => a.BookingId == booking.Id)));
        Assert.Equal(1, await _factory.WithDbValueAsync(db => db.Set<BookingStatusChange>()
            .CountAsync(h => h.BookingId == booking.Id && h.ToStatus == BookingStatus.Accepted)));
    }

    [RaceFact]
    public async Task Five_customers_asking_one_worker_for_the_same_time_at_once_get_one_booking()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var worker = await world.WorkerAsync();
        var slot = await world.TomorrowAsync("14:00");
        var customers = new List<TestCustomer>();
        for (var i = 0; i < AtOnce; i++)
        {
            customers.Add(await world.CustomerAsync($"Customer {i}"));
        }

        var answers = await AtTheSameMomentAsync(i =>
            _client.Post(customers[i].Account, BookingsUrl, world.Request(customers[i], worker, slot)));

        await AssertNoServerErrorAsync(answers);
        Assert.Single(answers, a => a.StatusCode == HttpStatusCode.Created);
        foreach (var refused in answers.Where(a => a.StatusCode != HttpStatusCode.Created))
        {
            Assert.Equal("SLOT_TAKEN", await Code(refused));
        }

        var open = await _factory.WithDbValueAsync(db => db.Set<Booking>()
            .CountAsync(b => b.ProviderId == worker.Provider.Id && b.SlotStart == slot.Start));
        Assert.Equal(1, open);
    }

    [RaceFact]
    public async Task One_booking_request_sent_five_times_at_once_with_one_key_books_once()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var request = world.Request(customer, worker, await world.TomorrowAsync("11:00"));
        var key = Guid.NewGuid().ToString();

        var answers = await AtTheSameMomentAsync(_ => _client.SendAsync(customer.Account, HttpMethod.Post, BookingsUrl,
            request, headers: new Dictionary<string, string> { ["Idempotency-Key"] = key }));

        await AssertNoServerErrorAsync(answers);
        var created = answers.Where(a => a.StatusCode == HttpStatusCode.Created).ToList();
        Assert.NotEmpty(created);
        var ids = new HashSet<string?>();
        foreach (var answer in created)
        {
            ids.Add((await Json(answer)).GetProperty("publicId").GetString());
        }

        Assert.Single(ids); // a repeat gets the first answer back, never a second booking
        Assert.Equal(1, await _factory.WithDbValueAsync(db => db.Set<Booking>().CountAsync(b => b.CustomerUserId == customer.Account.UserId)));
    }

    [RaceFact]
    public async Task A_payment_checked_and_called_back_at_once_is_recorded_once()
    {
        var job = await PaidReadyJobAsync();
        var started = await Json(await _client.Post(job.Customer.Account, "/api/v1/payments/initiate",
            new { bookingId = job.BookingId, purpose = "BookingPayment", returnUrl = ReturnUrl }));
        var checkoutId = started.GetProperty("launch").GetProperty("url").GetString()!.Split('/')[^1];
        var paymentId = started.GetProperty("paymentPublicId").GetString()!;
        var attemptId = started.GetProperty("attemptId").GetString();
        Gateway.Finish(checkoutId, "pay");
        var callback = Gateway.Callback(checkoutId)!.Value;

        // The customer's return page, a second tab and the payment company's callbacks all arrive together.
        var answers = await AtTheSameMomentAsync(i => i % 2 == 0
            ? _client.Post(job.Customer.Account, $"/api/v1/payments/{paymentId}/verify", new { attemptId })
            : PostCallbackAsync(callback.Body, callback.Signature));

        await AssertNoServerErrorAsync(answers);
        var payment = await _factory.WithDbValueAsync(db => db.Set<Payment>().AsNoTracking()
            .SingleAsync(p => p.PublicId == Guid.Parse(paymentId)));
        Assert.Equal(PaymentStatus.Paid, payment.Status);
        var paidJournals = await _factory.WithDbValueAsync(db => db.Set<LedgerEntry>()
            .Where(e => e.PaymentId == payment.Id && e.Description.StartsWith("L-2"))
            .Select(e => e.JournalId).Distinct().CountAsync());
        Assert.Equal(1, paidJournals);
        await AssertJournalsBalanceAsync(job.BookingId);
    }

    [RaceFact]
    public async Task A_refund_approved_three_times_at_once_refunds_once()
    {
        var job = await PaidReadyJobAsync();
        var paymentId = await PayAsync(job);
        var admin = await TestAccounts.StaffAsync(_factory, "payments.view", "refunds.approve");
        Guid refund;
        using (var scope = _factory.Services.CreateScope())
        {
            refund = (await scope.ServiceProvider.GetRequiredService<WorkerMarketplace.Application.Payments.RefundService>()
                .RequestAsync(paymentId, 200, FaultParty.Provider, null, "Race test refund", default)).PublicId;
        }

        var etag = (await _client.Get(admin, $"/api/v1/admin/refunds/{refund}")).Headers.ETag?.Tag;
        var answers = await AtTheSameMomentAsync(_ => _client.SendAsync(admin, HttpMethod.Post,
            $"/api/v1/admin/refunds/{refund}/approve", new { reason = new { text = "Agreed in the dispute." } },
            idempotencyKey: true, ifMatch: etag), times: 3);

        await AssertNoServerErrorAsync(answers);
        Assert.Single(answers, a => a.StatusCode == HttpStatusCode.OK);
        var stored = await _factory.WithDbValueAsync(db => db.Set<Refund>().AsNoTracking().SingleAsync(r => r.PublicId == refund));
        Assert.Equal(RefundStatus.Processed, stored.Status);
        var payment = await Json(await _client.Get(admin, $"/api/v1/admin/payments/{paymentId}"));
        var transaction = payment.GetProperty("transactions").EnumerateArray()
            .First(t => t.GetProperty("kind").GetString() == "Verify").GetProperty("gatewayReference").GetString()!;
        Assert.Equal(1, Gateway.RefundCount(transaction));
        // One "who bears it" journal (L-6a) and one "money sent" journal (L-6b), as for a single approval.
        var refundJournals = await _factory.WithDbValueAsync(db => db.Set<LedgerEntry>()
            .Where(e => e.RefundId == stored.Id).Select(e => new { e.JournalId, e.Description }).Distinct().ToListAsync());
        Assert.Equal(2, refundJournals.Select(j => j.JournalId).Distinct().Count());
        Assert.Single(refundJournals.Select(j => j.JournalId).Distinct(),
            id => refundJournals.Any(j => j.JournalId == id && j.Description.StartsWith("L-6b", StringComparison.Ordinal)));
        await AssertJournalsBalanceAsync(job.BookingId);
    }

    /// <summary>Starts every request first, then lets them all go at once.</summary>
    private static async Task<List<HttpResponseMessage>> AtTheSameMomentAsync(Func<int, Task<HttpResponseMessage>> send,
        int times = AtOnce)
    {
        using var gate = new SemaphoreSlim(0, times);
        var tasks = Enumerable.Range(0, times).Select(async i =>
        {
            await gate.WaitAsync();
            return await send(i);
        }).ToList();
        gate.Release(times);
        return [.. await Task.WhenAll(tasks)];
    }

    private static async Task AssertNoServerErrorAsync(List<HttpResponseMessage> answers)
    {
        foreach (var answer in answers.Where(a => (int)a.StatusCode >= 500))
        {
            Assert.Fail($"Server error {(int)answer.StatusCode}: {await answer.Content.ReadAsStringAsync()}");
        }
    }

    private sealed record ReadyJob(TestCustomer Customer, TestProvider Worker, string BookingId);

    /// <summary>An online-payment job at 10 % commission, finished with the customer's completion code.</summary>
    private async Task<ReadyJob> PaidReadyJobAsync()
    {
        var world = await BookingTestWorld.CreateAsync(_factory);
        await world.SetCommissionAsync(10);
        var customer = await world.CustomerAsync();
        var worker = await world.WorkerAsync();
        var request = JsonSerializer.SerializeToElement(world.Request(customer, worker, await world.TomorrowAsync("09:00")));
        var body = JsonSerializer.Deserialize<Dictionary<string, object?>>(request.GetRawText())!;
        body["paymentMethod"] = "Online";
        var bookingId = await _client.BookAsync(customer, body);
        await Step(worker.Account, bookingId, "accept", new { });
        await Step(worker.Account, bookingId, "start-travel", new { });
        var arrival = (await Json(await _client.Get(customer.Account, Booking(bookingId) + "/otp/arrival")))
            .GetProperty("code").GetString();
        await Step(worker.Account, bookingId, "verify-arrival", new { code = arrival });
        await Step(worker.Account, bookingId, "start-work", new { });
        await Step(worker.Account, bookingId, "submit-work", new { notes = "Fixed the tap." });
        var completion = (await Json(await _client.Get(customer.Account, Booking(bookingId) + "/otp/completion")))
            .GetProperty("code").GetString();
        await Step(worker.Account, bookingId, "verify-completion", new { code = completion });
        return new ReadyJob(customer, worker, bookingId);
    }

    private async Task<Guid> PayAsync(ReadyJob job)
    {
        var started = await Json(await _client.Post(job.Customer.Account, "/api/v1/payments/initiate",
            new { bookingId = job.BookingId, purpose = "BookingPayment", returnUrl = ReturnUrl }));
        Gateway.Finish(started.GetProperty("launch").GetProperty("url").GetString()!.Split('/')[^1], "pay");
        var paymentId = started.GetProperty("paymentPublicId").GetString()!;
        var verified = await Json(await _client.Post(job.Customer.Account, $"/api/v1/payments/{paymentId}/verify",
            new { attemptId = started.GetProperty("attemptId").GetString() }));
        Assert.Equal("Paid", verified.GetProperty("status").GetString());
        return Guid.Parse(paymentId);
    }

    private async Task Step(TestAccount account, string bookingId, string action, object body)
    {
        var answer = await _client.Post(account, Booking(bookingId) + "/" + action, body);
        Assert.True(answer.IsSuccessStatusCode, $"{action}: {(int)answer.StatusCode} {await answer.Content.ReadAsStringAsync()}");
    }

    private async Task<HttpResponseMessage> PostCallbackAsync(string body, string? signature)
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        using var request = new HttpRequestMessage(HttpMethod.Post, Webhook)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        if (signature is not null)
        {
            request.Headers.Add("X-Signature", signature);
        }

        return await client.SendAsync(request);
    }

    private Task<Booking> StoredAsync(string bookingId) =>
        _factory.WithDbValueAsync(db => db.Set<Booking>().AsNoTracking().SingleAsync(b => b.PublicId == Guid.Parse(bookingId)));

    private async Task AssertJournalsBalanceAsync(string bookingId)
    {
        var booking = await StoredAsync(bookingId);
        var unbalanced = await _factory.WithDbValueAsync(db => db.Set<LedgerEntry>()
            .Where(e => e.BookingId == booking.Id).GroupBy(e => e.JournalId)
            .Where(g => g.Sum(e => e.Debit) != g.Sum(e => e.Credit)).CountAsync());
        Assert.Equal(0, unbalanced);
    }
}
